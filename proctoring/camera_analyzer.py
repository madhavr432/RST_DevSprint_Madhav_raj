"""Webcam frame analyzer using MediaPipe FaceLandmarker and ObjectDetector."""

from __future__ import annotations

import base64
import math
import threading
import urllib.request
from dataclasses import dataclass
from pathlib import Path
from typing import Optional

import cv2
import mediapipe as mp
import numpy as np
from mediapipe.tasks import python as mp_python
from mediapipe.tasks.python import vision

MODELS_DIR = Path(__file__).resolve().parent / "models"
FACE_MODEL_PATH = MODELS_DIR / "face_landmarker.task"
OBJECT_MODEL_PATH = MODELS_DIR / "efficientdet_lite0.tflite"

FACE_MODEL_URL = (
    "https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/latest/face_landmarker.task"
)
OBJECT_MODEL_URL = (
    "https://storage.googleapis.com/mediapipe-models/object_detector/efficientdet_lite0/int8/latest/efficientdet_lite0.tflite"
)

# Calibration thresholds for flagging violations.
PHONE_SCORE_THRESHOLD = 0.36
YAW_THRESHOLD_DEG = 26.0
PITCH_THRESHOLD_DEG = 26.0
THUMBNAIL_MAX_WIDTH = 480


def ensure_models_present() -> None:
    """Downloads required MediaPipe model files if missing locally."""
    MODELS_DIR.mkdir(parents=True, exist_ok=True)
    if not FACE_MODEL_PATH.exists():
        urllib.request.urlretrieve(FACE_MODEL_URL, FACE_MODEL_PATH)
    if not OBJECT_MODEL_PATH.exists():
        urllib.request.urlretrieve(OBJECT_MODEL_URL, OBJECT_MODEL_PATH)


@dataclass
class CameraAnalysisResult:
    face_count: int
    looking_away: bool
    yaw_deg: float
    pitch_deg: float
    phone_detected: bool
    phone_confidence: float
    camera_blocked: bool
    annotated_snapshot_b64: Optional[str] = None
    reason_tags: list[str] = None

    def __post_init__(self) -> None:
        if self.reason_tags is None:
            self.reason_tags = []


def _extract_head_pose_deg(transform_matrix: np.ndarray) -> tuple[float, float]:
    """Extracts approximate yaw (left/right) and pitch (up/down) in degrees from 4x4 matrix."""
    rot = np.asarray(transform_matrix[:3, :3], dtype=np.float64)
    sy = math.sqrt(rot[0, 0] * rot[0, 0] + rot[1, 0] * rot[1, 0])
    if sy > 1e-6:
        pitch_rad = math.atan2(rot[2, 1], rot[2, 2])
        yaw_rad = math.atan2(-rot[2, 0], sy)
    else:
        pitch_rad = math.atan2(-rot[1, 2], rot[1, 1])
        yaw_rad = math.atan2(-rot[2, 0], 0.0)

    pitch_deg = math.degrees(pitch_rad)
    yaw_deg = math.degrees(yaw_rad)
    return round(yaw_deg, 1), round(pitch_deg, 1)


def _encode_thumbnail_b64(frame_bgr: np.ndarray) -> str:
    """Resizes frame to compact width and encodes as base64 JPEG."""
    h, w = frame_bgr.shape[:2]
    if w > THUMBNAIL_MAX_WIDTH:
        scale = THUMBNAIL_MAX_WIDTH / float(w)
        frame_bgr = cv2.resize(frame_bgr, (THUMBNAIL_MAX_WIDTH, int(h * scale)), interpolation=cv2.INTER_AREA)
    ok, buf = cv2.imencode(".jpg", frame_bgr, [int(cv2.IMWRITE_JPEG_QUALITY), 75])
    if not ok:
        return ""
    return base64.b64encode(buf.tobytes()).decode("ascii")


class CameraAnalyzer:
    """Thread-safe wrapper around MediaPipe FaceLandmarker and ObjectDetector."""

    def __init__(self) -> None:
        ensure_models_present()
        self._lock = threading.Lock()

        face_options = vision.FaceLandmarkerOptions(
            base_options=mp_python.BaseOptions(model_asset_path=str(FACE_MODEL_PATH)),
            running_mode=vision.RunningMode.IMAGE,
            num_faces=4,
            min_face_detection_confidence=0.45,
            min_face_presence_confidence=0.45,
            min_tracking_confidence=0.45,
            output_face_blendshapes=False,
            output_facial_transformation_matrixes=True,
        )
        self._face_landmarker = vision.FaceLandmarker.create_from_options(face_options)

        object_options = vision.ObjectDetectorOptions(
            base_options=mp_python.BaseOptions(model_asset_path=str(OBJECT_MODEL_PATH)),
            running_mode=vision.RunningMode.IMAGE,
            score_threshold=PHONE_SCORE_THRESHOLD,
            max_results=5,
            category_allowlist=["cell phone"],
        )
        self._object_detector = vision.ObjectDetector.create_from_options(object_options)

    def analyze_frame(self, image_bytes: bytes, render_snapshot: bool = True) -> CameraAnalysisResult:
        """Analyzes raw JPEG/PNG frame bytes for face count, head pose, camera occlusion, and smartphones."""
        arr = np.frombuffer(image_bytes, dtype=np.uint8)
        frame_bgr = cv2.imdecode(arr, cv2.IMREAD_COLOR)
        if frame_bgr is None or frame_bgr.size == 0:
            return CameraAnalysisResult(
                face_count=0,
                looking_away=False,
                yaw_deg=0.0,
                pitch_deg=0.0,
                phone_detected=False,
                phone_confidence=0.0,
                camera_blocked=True,
                reason_tags=["Invalid or empty camera frame"],
            )

        gray = cv2.cvtColor(frame_bgr, cv2.COLOR_BGR2GRAY)
        mean_luma = float(np.mean(gray))
        std_luma = float(np.std(gray))
        if mean_luma < 12.0 and std_luma < 6.0:
            snap = _encode_thumbnail_b64(frame_bgr.copy()) if render_snapshot else None
            return CameraAnalysisResult(
                face_count=0,
                looking_away=False,
                yaw_deg=0.0,
                pitch_deg=0.0,
                phone_detected=False,
                phone_confidence=0.0,
                camera_blocked=True,
                annotated_snapshot_b64=snap,
                reason_tags=[f"Camera feed appears covered or black (luma={mean_luma:.1f})"],
            )

        frame_rgb = cv2.cvtColor(frame_bgr, cv2.COLOR_BGR2RGB)
        mp_image = mp.Image(image_format=mp.ImageFormat.SRGB, data=frame_rgb)

        with self._lock:
            face_res = self._face_landmarker.detect(mp_image)
            obj_res = self._object_detector.detect(mp_image)

        face_count = len(face_res.face_landmarks)
        yaw_deg = 0.0
        pitch_deg = 0.0
        looking_away = False
        phone_detected = False
        phone_confidence = 0.0
        reasons: list[str] = []

        annotated = frame_bgr.copy() if render_snapshot else None
        h, w = frame_bgr.shape[:2]

        if face_count == 0:
            reasons.append("No face detected in camera frame")
        elif face_count > 1:
            reasons.append(f"{face_count} faces detected in camera frame")
            if annotated is not None:
                for landmarks in face_res.face_landmarks:
                    xs = [int(lm.x * w) for lm in landmarks]
                    ys = [int(lm.y * h) for lm in landmarks]
                    cv2.rectangle(annotated, (min(xs), min(ys)), (max(xs), max(ys)), (0, 140, 255), 2)
        else:
            if face_res.facial_transformation_matrixes:
                yaw_deg, pitch_deg = _extract_head_pose_deg(face_res.facial_transformation_matrixes[0])
                if abs(yaw_deg) > YAW_THRESHOLD_DEG or abs(pitch_deg) > PITCH_THRESHOLD_DEG:
                    looking_away = True
                    reasons.append(f"Looking away from screen (yaw={yaw_deg} deg, pitch={pitch_deg} deg)")

        for det in obj_res.detections:
            for cat in det.categories:
                if (cat.category_name or "").lower() == "cell phone" and cat.score >= PHONE_SCORE_THRESHOLD:
                    phone_detected = True
                    if cat.score > phone_confidence:
                        phone_confidence = float(cat.score)
                    if annotated is not None and det.bounding_box is not None:
                        bb = det.bounding_box
                        x1, y1 = max(0, bb.origin_x), max(0, bb.origin_y)
                        x2, y2 = min(w, bb.origin_x + bb.width), min(h, bb.origin_y + bb.height)
                        cv2.rectangle(annotated, (x1, y1), (x2, y2), (0, 0, 230), 3)
                        cv2.putText(
                            annotated,
                            f"PHONE {cat.score:.0%}",
                            (x1, max(20, y1 - 8)),
                            cv2.FONT_HERSHEY_SIMPLEX,
                            0.6,
                            (0, 0, 230),
                            2,
                        )

        if phone_detected:
            reasons.append(f"Smartphone detected ({phone_confidence:.0%} confidence)")

        has_violation = face_count == 0 or face_count > 1 or looking_away or phone_detected
        snap_b64 = _encode_thumbnail_b64(annotated) if (render_snapshot and has_violation and annotated is not None) else None

        return CameraAnalysisResult(
            face_count=face_count,
            looking_away=looking_away,
            yaw_deg=yaw_deg,
            pitch_deg=pitch_deg,
            phone_detected=phone_detected,
            phone_confidence=round(phone_confidence, 3),
            camera_blocked=False,
            annotated_snapshot_b64=snap_b64,
            reason_tags=reasons,
        )
