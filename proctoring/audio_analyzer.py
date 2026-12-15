"""Microphone PCM/WAV speech & tamper analyzer without external ffmpeg dependencies."""

from __future__ import annotations

import io
import math
import wave
from dataclasses import dataclass

import numpy as np
from scipy.signal import butter, sosfilt

TARGET_SAMPLE_RATE = 16000
VOICE_LOW_HZ = 300.0
VOICE_HIGH_HZ = 3400.0

# Precompute 4th-order vocal bandpass filter coefficients for 16 kHz audio.
_VOCAL_SOS = butter(4, [VOICE_LOW_HZ, VOICE_HIGH_HZ], btype="bandpass", fs=TARGET_SAMPLE_RATE, output="sos")


@dataclass
class AudioAnalysisResult:
    mic_db: float
    speech_detected: bool
    voiced_seconds: float
    speech_confidence: float
    mic_muted_or_dead: bool
    updated_noise_floor: float
    reason: str = ""


def _decode_wav_mono(wav_bytes: bytes) -> tuple[np.ndarray, int]:
    """Decodes PCM 16-bit WAV bytes into float32 mono normalized [-1, 1]."""
    try:
        with wave.open(io.BytesIO(wav_bytes), "rb") as wf:
            sample_rate = wf.getframerate()
            channels = wf.getnchannels()
            sampwidth = wf.getsampwidth()
            frames = wf.readframes(wf.getnframes())
    except (wave.Error, EOFError, ValueError):
        return np.array([], dtype=np.float32), 0

    if sampwidth != 2 or channels < 1 or not frames:
        return np.array([], dtype=np.float32), sample_rate

    samples = np.frombuffer(frames, dtype=np.int16).astype(np.float32) / 32768.0
    if channels > 1:
        samples = samples.reshape(-1, channels).mean(axis=1)
    return samples, sample_rate


def analyze_audio_wav(wav_bytes: bytes, ambient_floor: float = 0.012) -> AudioAnalysisResult:
    """Analyzes a short WAV clip for human speech using vocal-band energy, ZCR, and adaptive floor."""
    if not wav_bytes:
        return AudioAnalysisResult(
            mic_db=-90.0,
            speech_detected=False,
            voiced_seconds=0.0,
            speech_confidence=0.0,
            mic_muted_or_dead=True,
            updated_noise_floor=ambient_floor,
            reason="Empty microphone audio payload",
        )

    samples, sample_rate = _decode_wav_mono(wav_bytes)
    if samples.size < 400:
        return AudioAnalysisResult(
            mic_db=-90.0,
            speech_detected=False,
            voiced_seconds=0.0,
            speech_confidence=0.0,
            mic_muted_or_dead=True,
            updated_noise_floor=ambient_floor,
            reason="Insufficient audio samples",
        )

    # Check if mic stream is digitally zeroed / dead.
    zero_ratio = float(np.mean(np.abs(samples) < 1e-6))
    overall_rms = float(np.sqrt(np.mean(samples * samples)))
    mic_db = round(20.0 * math.log10(max(overall_rms, 1e-6)), 1)

    if zero_ratio > 0.995:
        return AudioAnalysisResult(
            mic_db=mic_db,
            speech_detected=False,
            voiced_seconds=0.0,
            speech_confidence=0.0,
            mic_muted_or_dead=True,
            updated_noise_floor=ambient_floor,
            reason="Microphone stream is silent / zeroed out",
        )

    # Resample linearly if browser hardware sample rate differs from 16 kHz.
    if sample_rate != TARGET_SAMPLE_RATE and sample_rate > 0:
        target_len = max(1, int(round(samples.size * (TARGET_SAMPLE_RATE / float(sample_rate)))))
        samples = np.interp(
            np.linspace(0, samples.size - 1, target_len),
            np.arange(samples.size),
            samples,
        ).astype(np.float32)

    vocal = sosfilt(_VOCAL_SOS, samples)

    frame_len = int(TARGET_SAMPLE_RATE * 0.03)  # 30ms frames = 480 samples
    num_frames = samples.size // frame_len
    if num_frames == 0:
        return AudioAnalysisResult(
            mic_db=mic_db,
            speech_detected=False,
            voiced_seconds=0.0,
            speech_confidence=0.0,
            mic_muted_or_dead=False,
            updated_noise_floor=ambient_floor,
        )

    dynamic_threshold = max(0.016, min(0.08, ambient_floor * 2.8))
    voiced_frames = 0
    quiet_rms_values: list[float] = []

    for idx in range(num_frames):
        s_raw = samples[idx * frame_len : (idx + 1) * frame_len]
        s_voc = vocal[idx * frame_len : (idx + 1) * frame_len]

        raw_rms = float(np.sqrt(np.mean(s_raw * s_raw)))
        voc_rms = float(np.sqrt(np.mean(s_voc * s_voc)))
        band_ratio = voc_rms / (raw_rms + 1e-6)
        zcr = float(np.mean(np.abs(np.diff(np.signbit(s_voc)))))

        is_voiced = (
            voc_rms > dynamic_threshold
            and band_ratio >= 0.42
            and 0.02 <= zcr <= 0.38
        )
        if is_voiced:
            voiced_frames += 1
        else:
            quiet_rms_values.append(voc_rms)

    # Smooth ambient floor only from quiet frames (slow adaptation).
    new_floor = ambient_floor
    if quiet_rms_values:
        median_quiet = float(np.median(quiet_rms_values))
        new_floor = round(max(0.006, min(0.035, 0.85 * ambient_floor + 0.15 * median_quiet)), 5)

    voiced_seconds = round(voiced_frames * 0.03, 2)
    clip_seconds = num_frames * 0.03
    voiced_ratio = voiced_frames / float(num_frames)

    # Require meaningful continuous speech (~0.45s+) to avoid flagging single keystrokes or coughs.
    speech_detected = voiced_seconds >= 0.45 and voiced_ratio >= 0.28
    confidence = round(min(0.99, voiced_ratio * 1.45), 2) if speech_detected else 0.0
    reason = f"Human speech detected ({voiced_seconds:.2f}s voiced in {clip_seconds:.1f}s window, {mic_db:.0f} dBFS)" if speech_detected else ""

    return AudioAnalysisResult(
        mic_db=mic_db,
        speech_detected=speech_detected,
        voiced_seconds=voiced_seconds,
        speech_confidence=confidence,
        mic_muted_or_dead=False,
        updated_noise_floor=new_floor,
        reason=reason,
    )
