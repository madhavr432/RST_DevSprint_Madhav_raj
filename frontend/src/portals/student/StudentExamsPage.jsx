import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Play, Clock, FileText, Camera, Mic, CheckCircle2, AlertTriangle } from 'lucide-react';
import { attemptsApi, proctoringApi } from '../../api/client';
import { formatCountdown, formatLocalDateTime } from '../../utils/dateTime';
import {
  captureVideoFrameBlob,
  createAudioCapturePipeline,
  stopMediaStream,
} from '../../utils/proctoringMedia';

const STATUS_BADGE = {
  Available: 'badge-success',
  InProgress: 'badge-warning',
  Upcoming: 'badge-info',
  Submitted: 'badge-primary',
  AutoFinalized: 'badge-primary',
  Missed: 'badge-danger',
};

export function StudentExamsPage() {
  const [exams, setExams] = useState([]);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);
  const [selectedExam, setSelectedExam] = useState(null);
  const [hwStatus, setHwStatus] = useState({
    checking: false,
    streamReady: false,
    faceOk: false,
    micOk: false,
    micLevel: 0,
    error: '',
    aiHint: '',
  });
  const previewVideoRef = useRef(null);
  const streamRef = useRef(null);
  const audioPipeRef = useRef(null);
  const hwTimerRef = useRef(null);
  const navigate = useNavigate();

  useEffect(() => {
    attemptsApi
      .assigned()
      .then(setExams)
      .catch((err) => setError(err.message))
      .finally(() => setLoading(false));
  }, []);

  const stopHardwareCheck = () => {
    if (hwTimerRef.current) {
      clearTimeout(hwTimerRef.current);
      hwTimerRef.current = null;
    }
    if (audioPipeRef.current) {
      audioPipeRef.current.destroy();
      audioPipeRef.current = null;
    }
    stopMediaStream(streamRef.current);
    streamRef.current = null;
    if (previewVideoRef.current) {
      previewVideoRef.current.srcObject = null;
    }
  };

  async function runHardwareCheck() {
    stopHardwareCheck();
    setHwStatus({
      checking: true,
      streamReady: false,
      faceOk: false,
      micOk: false,
      micLevel: 0,
      error: '',
      aiHint: '',
    });

    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        video: { width: { ideal: 640 }, height: { ideal: 480 }, facingMode: 'user' },
        audio: { echoCancellation: true, noiseSuppression: true },
      });

      streamRef.current = stream;
      if (previewVideoRef.current) {
        previewVideoRef.current.srcObject = stream;
        await previewVideoRef.current.play().catch(() => {});
      }

      audioPipeRef.current = createAudioCapturePipeline(stream, (lvl) => {
        setHwStatus((prev) => ({ ...prev, micLevel: lvl }));
      });

      const hasVideo = stream.getVideoTracks().some((t) => t.readyState === 'live');
      const hasAudio = stream.getAudioTracks().some((t) => t.readyState === 'live');

      setHwStatus((prev) => ({
        ...prev,
        checking: false,
        streamReady: hasVideo && hasAudio,
        faceOk: hasVideo,
        micOk: hasAudio,
        aiHint: 'Checking face framing via AI proctoring engine...',
      }));

      hwTimerRef.current = setTimeout(async () => {
        hwTimerRef.current = null;
        if (!streamRef.current || !previewVideoRef.current) return;
        const frameBlob = await captureVideoFrameBlob(previewVideoRef.current);
        const audioBlob = audioPipeRef.current?.extractRecentWavBlob?.() || null;
        if (!frameBlob) return;

        try {
          const check = await proctoringApi.checkHardware(frameBlob, audioBlob);
          if (!streamRef.current) return;
          setHwStatus((prev) => ({
            ...prev,
            faceOk: check.faceOk,
            micOk: check.micOk,
            aiHint: check.message,
          }));
        } catch {
          if (!streamRef.current) return;
          setHwStatus((prev) => ({
            ...prev,
            aiHint: 'Camera & Mic streams active (start Python proctoring service on :8000 for live AI framing check).',
          }));
        }
      }, 900);
    } catch (err) {
      setHwStatus({
        checking: false,
        streamReady: false,
        faceOk: false,
        micOk: false,
        micLevel: 0,
        error:
          err?.message ||
          'Camera and Microphone permission is required to start this proctored examination.',
        aiHint: '',
      });
    }
  }

  useEffect(() => {
    if (selectedExam?.requireAiProctoring) {
      runHardwareCheck();
    } else {
      stopHardwareCheck();
    }
    return () => stopHardwareCheck();
  }, [selectedExam]);

  async function enterExam(examinationId) {
    stopHardwareCheck();
    try {
      if (document.documentElement.requestFullscreen && !document.fullscreenElement) {
        await document.documentElement.requestFullscreen().catch(() => {});
      }
    } catch {
      // Fullscreen may require explicit user interaction in some browsers; runner also shows a button.
    }
    navigate(`/student/exam/${examinationId}`);
  }

  if (loading) return <div>Loading assigned examinations...</div>;

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>Assigned Examinations</h1>
          <p>Examinations can only be started inside the server-enforced schedule window.</p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      {exams.length === 0 ? (
        <div className="card">
          <p style={{ margin: 0, color: 'var(--text-muted)' }}>No published examinations are assigned to you yet.</p>
        </div>
      ) : (
        <div className="cards-grid">
          {exams.map((ex) => {
            const canStartOrResume =
              ex.studentExamStatus === 'Available' || ex.studentExamStatus === 'InProgress';

            return (
              <div className="card exam-card" key={ex.examinationId}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '0.75rem' }}>
                  <div>
                    <span className="badge badge-info">{ex.subjectCode}</span>
                    <h2 style={{ margin: '0.5rem 0 0.15rem', fontSize: '1.18rem' }}>{ex.title}</h2>
                  </div>
                  <span className={`badge ${STATUS_BADGE[ex.studentExamStatus] || ''}`}>
                    {ex.studentExamStatus}
                  </span>
                </div>

                {ex.description && (
                  <p style={{ margin: 0, color: 'var(--text-muted)', fontSize: '0.9rem' }}>{ex.description}</p>
                )}

                <div className="exam-card-meta">
                  <div className="exam-meta-row">
                    <span><strong>Opens:</strong> {formatLocalDateTime(ex.scheduledStartUtc)}</span>
                  </div>
                  <div className="exam-meta-row">
                    <span><strong>Closes:</strong> {formatLocalDateTime(ex.scheduledEndUtc)}</span>
                  </div>
                  <div className="exam-meta-row" style={{ borderTop: '1px solid var(--border)', paddingTop: '0.35rem', marginTop: '0.1rem' }}>
                    <span><strong>Duration:</strong> {ex.durationMinutes ? `${ex.durationMinutes} min` : 'Entire window'}</span>
                    <span><strong>Questions:</strong> {ex.questionCount}</span>
                    <span><strong>Marks:</strong> {ex.totalMarks} (Pass {ex.passingMarks})</span>
                  </div>
                  {ex.requireAiProctoring && (
                    <div style={{ color: 'var(--student-accent)', fontWeight: 600, fontSize: '0.8rem', display: 'flex', alignItems: 'center', gap: '0.35rem' }}>
                      <Camera size={13} /> <Mic size={13} /> Camera &amp; Microphone AI Proctoring Required
                    </div>
                  )}
                  {ex.studentExamStatus === 'InProgress' && ex.remainingSeconds !== null && (
                    <div style={{ color: 'var(--warning)', fontWeight: 700, marginTop: '0.15rem' }}>
                      <Clock size={14} style={{ verticalAlign: 'middle' }} /> Remaining: {formatCountdown(ex.remainingSeconds)}
                    </div>
                  )}
                </div>

                <div className="row-actions" style={{ paddingTop: '0.15rem' }}>
                  {canStartOrResume ? (
                    <button
                      type="button"
                      className="btn btn-student"
                      onClick={() => setSelectedExam(ex)}
                    >
                      <Play size={15} /> {ex.studentExamStatus === 'InProgress' ? 'Resume Exam' : 'Start Exam'}
                    </button>
                  ) : (
                    <button type="button" className="btn btn-outline" disabled>
                      <FileText size={15} /> {ex.studentExamStatus}
                    </button>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}

      {selectedExam && (
        <div className="modal-backdrop">
          <div className="modal">
            <div className="modal-header">
              <h2>Examination Instructions</h2>
              <button type="button" className="btn btn-outline btn-sm" onClick={() => setSelectedExam(null)}>
                Cancel
              </button>
            </div>
            <p><strong>{selectedExam.title}</strong> ({selectedExam.subjectName})</p>
            <p style={{ color: 'var(--text-muted)' }}>
              {selectedExam.instructions ||
                'Read each question carefully. Your answers save automatically. Do not switch tabs, exit fullscreen, or attempt to copy questions.'}
            </p>
            <div className="alert alert-warning">
              <span>
                <strong>Monitoring Notice:</strong> Tab switches, focus loss, fullscreen exits, and copy/paste attempts
                trigger immediate warnings and are logged for staff review. Copying questions produces scrambled characters.
                {selectedExam.requireAiProctoring &&
                  ' This exam also enforces live Webcam & Microphone proctoring (disabling or blocking media will be logged).'}
              </span>
            </div>

            {selectedExam.requireAiProctoring && (
              <div className="proctor-panel">
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '0.6rem', gap: '0.5rem' }}>
                  <strong style={{ fontSize: '0.9rem' }}>Mandatory Camera &amp; Microphone Check</strong>
                  <button type="button" className="btn btn-outline btn-sm" onClick={runHardwareCheck}>
                    Re-Check Hardware
                  </button>
                </div>

                {hwStatus.error ? (
                  <div className="alert alert-error" style={{ marginBottom: '0.5rem' }}>
                    <AlertTriangle size={18} />
                    <span>{hwStatus.error}</span>
                  </div>
                ) : (
                  <div className="form-grid" style={{ alignItems: 'center' }}>
                    <video ref={previewVideoRef} muted autoPlay playsInline className="proctor-video" />
                    <div style={{ display: 'grid', gap: '0.55rem', fontSize: '0.85rem' }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: '0.4rem', color: hwStatus.streamReady ? 'var(--success)' : 'var(--text-muted)', fontWeight: 700 }}>
                        <CheckCircle2 size={16} />
                        <span>Camera: {hwStatus.streamReady ? 'Connected' : hwStatus.checking ? 'Requesting...' : 'Blocked'}</span>
                      </div>
                      <div>
                        <div style={{ display: 'flex', alignItems: 'center', gap: '0.4rem', fontWeight: 700, color: hwStatus.streamReady ? 'var(--success)' : 'var(--text-muted)' }}>
                          <Mic size={16} />
                          <span>Microphone Level</span>
                        </div>
                        <div className="mic-meter-track">
                          <div className="mic-meter-fill" style={{ width: `${hwStatus.micLevel}%` }} />
                        </div>
                      </div>
                      {hwStatus.aiHint && (
                        <div style={{ fontSize: '0.8rem', color: hwStatus.faceOk ? 'var(--success)' : 'var(--warning)' }}>
                          {hwStatus.aiHint}
                        </div>
                      )}
                    </div>
                  </div>
                )}
              </div>
            )}

            <div style={{ fontSize: '0.9rem', marginBottom: '1rem' }}>
              <div><strong>Duration:</strong> {selectedExam.durationMinutes ? `${selectedExam.durationMinutes} minutes` : 'Until scheduled end'}</div>
              <div><strong>Server Window Ends:</strong> {formatLocalDateTime(selectedExam.scheduledEndUtc)}</div>
              <div><strong>Total Marks:</strong> {selectedExam.totalMarks} (Passing: {selectedExam.passingMarks})</div>
            </div>
            <div className="row-actions" style={{ justifyContent: 'flex-end' }}>
              <button type="button" className="btn btn-outline" onClick={() => setSelectedExam(null)}>
                Go Back
              </button>
              <button
                type="button"
                className="btn btn-student"
                disabled={
                  selectedExam.requireAiProctoring &&
                  (!hwStatus.streamReady || !hwStatus.faceOk || !hwStatus.micOk)
                }
                onClick={() => enterExam(selectedExam.examinationId)}
              >
                Enter Fullscreen &amp; {selectedExam.studentExamStatus === 'InProgress' ? 'Resume' : 'Start'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
