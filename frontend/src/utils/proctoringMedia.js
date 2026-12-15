/**
 * Browser media utilities for AI Camera + Microphone proctoring:
 * - Captures compact 480px JPEG frames from a live <video> element.
 * - Maintains a sliding 16 kHz mono PCM ring buffer and exports WAV Blobs without ffmpeg/codec issues.
 * - Exposes normalized real-time mic loudness (0..100) for UI meters.
 */

const TARGET_SAMPLE_RATE = 16000;
const RING_SECONDS = 1.6;
const RING_SIZE = Math.floor(TARGET_SAMPLE_RATE * RING_SECONDS);

function downsampleTo16k(input, inputRate) {
  if (!inputRate || inputRate === TARGET_SAMPLE_RATE) {
    return input;
  }
  const ratio = inputRate / TARGET_SAMPLE_RATE;
  const outLength = Math.max(1, Math.floor(input.length / ratio));
  const out = new Float32Array(outLength);
  for (let i = 0; i < outLength; i++) {
    const srcIdx = Math.min(input.length - 1, Math.floor(i * ratio));
    out[i] = input[srcIdx];
  }
  return out;
}

function encodeWav16BitMono(samples, sampleRate = TARGET_SAMPLE_RATE) {
  const buffer = new ArrayBuffer(44 + samples.length * 2);
  const view = new DataView(buffer);

  const writeStr = (offset, str) => {
    for (let i = 0; i < str.length; i++) {
      view.setUint8(offset + i, str.charCodeAt(i));
    }
  };

  writeStr(0, 'RIFF');
  view.setUint32(4, 36 + samples.length * 2, true);
  writeStr(8, 'WAVE');
  writeStr(12, 'fmt ');
  view.setUint32(16, 16, true);
  view.setUint16(20, 1, true); // PCM
  view.setUint16(22, 1, true); // mono
  view.setUint32(24, sampleRate, true);
  view.setUint32(28, sampleRate * 2, true);
  view.setUint16(32, 2, true);
  view.setUint16(34, 16, true);
  writeStr(36, 'data');
  view.setUint32(40, samples.length * 2, true);

  let offset = 44;
  for (let i = 0; i < samples.length; i++) {
    const clamped = Math.max(-1, Math.min(1, samples[i]));
    view.setInt16(offset, clamped < 0 ? clamped * 0x8000 : clamped * 0x7fff, true);
    offset += 2;
  }

  return new Blob([buffer], { type: 'audio/wav' });
}

export function createAudioCapturePipeline(mediaStream, onLevelChange) {
  const AudioCtx = window.AudioContext || window.webkitAudioContext;
  const audioTracks = mediaStream?.getAudioTracks?.() || [];
  if (!AudioCtx || audioTracks.length === 0) {
    return null;
  }

  const ctx = new AudioCtx();
  if (ctx.state === 'suspended') {
    ctx.resume().catch(() => {});
  }

  const source = ctx.createMediaStreamSource(mediaStream);
  const processor = ctx.createScriptProcessor(2048, 1, 1);
  const silentGain = ctx.createGain();
  silentGain.gain.value = 0;

  const ring = new Float32Array(RING_SIZE);
  let writePos = 0;
  let totalWritten = 0;

  processor.onaudioprocess = (event) => {
    const raw = event.inputBuffer.getChannelData(0);
    const resampled = downsampleTo16k(raw, ctx.sampleRate);

    let sumSq = 0;
    for (let i = 0; i < resampled.length; i++) {
      const val = resampled[i];
      sumSq += val * val;
      ring[writePos] = val;
      writePos = (writePos + 1) % RING_SIZE;
      totalWritten++;
    }

    if (onLevelChange) {
      const rms = Math.sqrt(sumSq / Math.max(1, resampled.length));
      const meterPct = Math.min(100, Math.round(rms * 380));
      onLevelChange(meterPct);
    }
  };

  source.connect(processor);
  processor.connect(silentGain);
  silentGain.connect(ctx.destination);

  return {
    resumeIfSuspended() {
      if (ctx.state === 'suspended') {
        ctx.resume().catch(() => {});
      }
    },
    extractRecentWavBlob() {
      const count = Math.min(RING_SIZE, totalWritten);
      if (count < 800) return null;
      const ordered = new Float32Array(count);
      const start = (writePos - count + RING_SIZE) % RING_SIZE;
      for (let i = 0; i < count; i++) {
        ordered[i] = ring[(start + i) % RING_SIZE];
      }
      return encodeWav16BitMono(ordered, TARGET_SAMPLE_RATE);
    },
    destroy() {
      try {
        processor.disconnect();
        source.disconnect();
        silentGain.disconnect();
        if (ctx.state !== 'closed') {
          ctx.close().catch(() => {});
        }
      } catch {
        // Ignore teardown errors
      }
    },
  };
}

export function captureVideoFrameBlob(videoElement, maxWidth = 480) {
  return new Promise((resolve) => {
    if (!videoElement || videoElement.readyState < 2 || !videoElement.videoWidth) {
      resolve(null);
      return;
    }

    const vw = videoElement.videoWidth;
    const vh = videoElement.videoHeight;
    const scale = vw > maxWidth ? maxWidth / vw : 1;
    const canvas = document.createElement('canvas');
    canvas.width = Math.round(vw * scale);
    canvas.height = Math.round(vh * scale);

    const ctx = canvas.getContext('2d');
    if (!ctx) {
      resolve(null);
      return;
    }

    ctx.drawImage(videoElement, 0, 0, canvas.width, canvas.height);
    canvas.toBlob((blob) => resolve(blob), 'image/jpeg', 0.78);
  });
}

export function stopMediaStream(stream) {
  if (!stream) return;
  try {
    stream.getTracks().forEach((t) => t.stop());
  } catch {
    // Ignore stop errors
  }
}
