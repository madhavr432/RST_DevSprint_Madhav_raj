"""ExamSphere AI Proctoring Microservice (FastAPI + MediaPipe + Speech Audio Engine)."""

from __future__ import annotations

import asyncio
from contextlib import asynccontextmanager
import threading
import time
from dataclasses import dataclass, field
from typing import Optional

from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from fastapi.middleware.cors import CORSMiddleware

from audio_analyzer import AudioAnalysisResult, analyze_audio_wav
from camera_analyzer import CameraAnalysisResult, CameraAnalyzer

_camera_analyzer: Optional[CameraAnalyzer] = None
_analyzer_lock = threading.Lock()
_state_lock = threading.Lock()

# Temporal smoothing, anti-spam cooldown & bounded state constants.
NO_FACE_STREAK_THRESHOLD = 2      # ~3 seconds across 1.5s polling ticks
LOOKING_AWAY_STREAK_THRESHOLD = 2 # ~3 seconds across 1.5s polling ticks
VOICE_STREAK_THRESHOLD = 2        # ~3 seconds of speech across ticks
COOLDOWN_SECONDS = 8.0
TRACKER_TTL_SECONDS = 7200.0
MAX_TRACKERS = 2000
MAX_UPLOAD_BYTES = 2 * 1024 * 1024


@dataclass
class AttemptTracker:
    no_face_streak: int = 0
    looking_away_streak: int = 0
    voice_streak: int = 0
    ambient_noise_floor: float = 0.012
    last_seen_at: float = 0.0
    last_emitted_at: dict[str, float] = field(default_factory=dict)

    def can_emit(self, cooldown_key: str, now: float, cooldown: float = COOLDOWN_SECONDS) -> bool:
        prev = self.last_emitted_at.get(cooldown_key, 0.0)
        if now - prev >= cooldown:
            self.last_emitted_at[cooldown_key] = now
            return True
        return False


_attempt_states: dict[int, AttemptTracker] = {}


def _prune_stale_trackers(now: float) -> None:
    stale_ids = [aid for aid, tr in _attempt_states.items() if now - tr.last_seen_at > TRACKER_TTL_SECONDS]
    for aid in stale_ids:
        del _attempt_states[aid]
    while len(_attempt_states) > MAX_TRACKERS:
        oldest_id = min(_attempt_states, key=lambda aid: _attempt_states[aid].last_seen_at)
        del _attempt_states[oldest_id]


def get_camera_analyzer() -> CameraAnalyzer:
    global _camera_analyzer
    if _camera_analyzer is None:
        with _analyzer_lock:
            if _camera_analyzer is None:
                _camera_analyzer = CameraAnalyzer()
    return _camera_analyzer


@asynccontextmanager
async def lifespan(_app: FastAPI):
    await asyncio.to_thread(get_camera_analyzer)
    yield


app = FastAPI(title="ExamSphere AI Proctoring Service", version="1.0.0", lifespan=lifespan)

app.add_middleware(
    CORSMiddleware,
    allow_origins=[
        "http://localhost:5173",
        "http://127.0.0.1:5173",
        "http://localhost:4173",
        "http://127.0.0.1:4173",
    ],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)


@app.get("/health")
def health() -> dict:
    analyzer = get_camera_analyzer()
    return {
        "status": "Healthy",
        "service": "ExamSphere AI Proctoring",
        "modelsLoaded": analyzer is not None,
    }


@app.post("/api/proctoring/check-hardware")
async def check_hardware(
    frame: UploadFile = File(...),
    audio: Optional[UploadFile] = File(None),
) -> dict:
    """Stateless pre-exam verification for student camera face visibility & microphone audio signal."""
    image_bytes = await frame.read()
    if len(image_bytes) > MAX_UPLOAD_BYTES:
        raise HTTPException(status_code=400, detail="Frame upload exceeds 2 MB limit.")

    wav_bytes: Optional[bytes] = None
    if audio is not None:
        wav_bytes = await audio.read()
        if len(wav_bytes) > MAX_UPLOAD_BYTES:
            raise HTTPException(status_code=400, detail="Audio upload exceeds 2 MB limit.")

    cam = await asyncio.to_thread(get_camera_analyzer().analyze_frame, image_bytes, False)

    mic_db = -90.0
    mic_ok = False
    if wav_bytes is not None:
        aud = await asyncio.to_thread(analyze_audio_wav, wav_bytes)
        mic_db = aud.mic_db
        mic_ok = not aud.mic_muted_or_dead

    face_ok = cam.face_count == 1 and not cam.camera_blocked
    return {
        "faceOk": face_ok,
        "faceCount": cam.face_count,
        "cameraBlocked": cam.camera_blocked,
        "micOk": mic_ok if audio is not None else True,
        "micDb": mic_db,
        "message": (
            "Camera & Microphone verified."
            if (face_ok and (mic_ok or audio is None))
            else "Ensure your face is clearly centered and your microphone is active."
        ),
    }


@app.post("/api/proctoring/analyze")
async def analyze_attempt_tick(
    attemptId: int = Form(...),
    frame: UploadFile = File(...),
    audio: Optional[UploadFile] = File(None),
) -> dict:
    """Runs camera + audio AI proctoring with per-attempt temporal smoothing & snapshot output."""
    now = time.monotonic()
    image_bytes = await frame.read()
    if len(image_bytes) > MAX_UPLOAD_BYTES:
        raise HTTPException(status_code=400, detail="Frame upload exceeds 2 MB limit.")

    wav_bytes: Optional[bytes] = None
    if audio is not None:
        wav_bytes = await audio.read()
        if len(wav_bytes) > MAX_UPLOAD_BYTES:
            raise HTTPException(status_code=400, detail="Audio upload exceeds 2 MB limit.")

    cam: CameraAnalysisResult = await asyncio.to_thread(
        get_camera_analyzer().analyze_frame, image_bytes, True
    )

    with _state_lock:
        _prune_stale_trackers(now)
        tracker = _attempt_states.setdefault(attemptId, AttemptTracker())
        tracker.last_seen_at = now
        noise_floor = tracker.ambient_noise_floor

    aud: Optional[AudioAnalysisResult] = None
    if wav_bytes is not None:
        aud = await asyncio.to_thread(analyze_audio_wav, wav_bytes, noise_floor)

    violations: list[dict] = []

    with _state_lock:
        tracker = _attempt_states.setdefault(attemptId, AttemptTracker())
        tracker.last_seen_at = now
        if aud is not None:
            tracker.ambient_noise_floor = aud.updated_noise_floor

        # 1. Camera Occlusion / Blocked
        if cam.camera_blocked:
            if tracker.can_emit("CameraBlocked", now, cooldown=10.0):
                violations.append(
                    {
                        "eventType": "CameraOrMicBlocked",
                        "details": "; ".join(cam.reason_tags) or "Camera feed is dark or blocked.",
                        "snapshotBase64": cam.annotated_snapshot_b64,
                    }
                )
        else:
            # 2. Face Count & Gaze
            if cam.face_count == 0:
                tracker.no_face_streak += 1
                tracker.looking_away_streak = 0
                if tracker.no_face_streak >= NO_FACE_STREAK_THRESHOLD and tracker.can_emit("NoFaceDetected", now):
                    violations.append(
                        {
                            "eventType": "NoFaceDetected",
                            "details": "No face visible in webcam during active exam.",
                            "snapshotBase64": cam.annotated_snapshot_b64,
                        }
                    )
            else:
                tracker.no_face_streak = 0

            if cam.face_count > 1 and tracker.can_emit("MultipleFaces", now):
                violations.append(
                    {
                        "eventType": "MultipleFaces",
                        "details": f"{cam.face_count} people detected in webcam frame.",
                        "snapshotBase64": cam.annotated_snapshot_b64,
                    }
                )

            if cam.face_count == 1 and cam.looking_away:
                tracker.looking_away_streak += 1
                if tracker.looking_away_streak >= LOOKING_AWAY_STREAK_THRESHOLD and tracker.can_emit("LookingAway", now):
                    violations.append(
                        {
                            "eventType": "LookingAway",
                            "details": f"Student looking away (yaw {cam.yaw_deg} deg, pitch {cam.pitch_deg} deg).",
                            "snapshotBase64": cam.annotated_snapshot_b64,
                        }
                    )
            elif cam.face_count == 1:
                tracker.looking_away_streak = 0

            # 3. Smartphone Detection
            if cam.phone_detected and tracker.can_emit("PhoneDetected", now):
                violations.append(
                    {
                        "eventType": "PhoneDetected",
                        "details": f"Cell phone detected in frame ({cam.phone_confidence:.0%} confidence).",
                        "snapshotBase64": cam.annotated_snapshot_b64,
                    }
                )

        # 4. Microphone Speech & Mute Detection
        if aud is not None:
            if aud.mic_muted_or_dead:
                tracker.voice_streak = 0
                if tracker.can_emit("MicBlocked", now, cooldown=10.0):
                    violations.append(
                        {
                            "eventType": "CameraOrMicBlocked",
                            "details": aud.reason or "Microphone stream became muted or unavailable.",
                            "snapshotBase64": None,
                        }
                    )
            elif aud.speech_detected:
                tracker.voice_streak += 1
                if (tracker.voice_streak >= VOICE_STREAK_THRESHOLD or aud.voiced_seconds >= 0.85) and tracker.can_emit(
                    "VoiceDetected", now
                ):
                    violations.append(
                        {
                            "eventType": "VoiceDetected",
                            "details": aud.reason,
                            "snapshotBase64": None,
                        }
                    )
            else:
                tracker.voice_streak = 0

    return {
        "attemptId": attemptId,
        "telemetry": {
            "faceCount": cam.face_count,
            "lookingAway": cam.looking_away,
            "yawDeg": cam.yaw_deg,
            "pitchDeg": cam.pitch_deg,
            "phoneDetected": cam.phone_detected,
            "cameraBlocked": cam.camera_blocked,
            "micDb": aud.mic_db if aud is not None else None,
            "speechDetected": aud.speech_detected if aud is not None else False,
        },
        "violations": violations,
    }
