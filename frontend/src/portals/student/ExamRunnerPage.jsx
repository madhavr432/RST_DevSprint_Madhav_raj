import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { AlertTriangle, Camera, CheckCircle2, Clock, Maximize2, Mic, Send } from 'lucide-react';
import { attemptsApi, proctoringApi, resultsApi } from '../../api/client';
import { useAuth } from '../../context/AuthContext';
import { formatCountdown } from '../../utils/dateTime';
import {
  captureVideoFrameBlob,
  createAudioCapturePipeline,
  stopMediaStream,
} from '../../utils/proctoringMedia';

function generateRandomGibberish(length = 72) {
  const chars = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789!@#$%^&*()-_=+[]{}';
  const bytes = new Uint8Array(length);
  crypto.getRandomValues(bytes);
  return Array.from(bytes, (b) => chars[b % chars.length]).join('');
}

export function ExamRunnerPage() {
  const { examinationId } = useParams();
  const navigate = useNavigate();
  const { user } = useAuth();

  const [session, setSession] = useState(null);
  const [answers, setAnswers] = useState({});
  const [currentIndex, setCurrentIndex] = useState(0);
  const [remainingSeconds, setRemainingSeconds] = useState(0);
  const [isFullscreen, setIsFullscreen] = useState(Boolean(document.fullscreenElement));
  const [warningAlert, setWarningAlert] = useState('');
  const [warningCount, setWarningCount] = useState(0);
  const [saveNote, setSaveNote] = useState('');
  const [error, setError] = useState('');
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [submittedSummary, setSubmittedSummary] = useState(null);
  const [proctorStatus, setProctorStatus] = useState({
    state: 'idle', // idle | connecting | active | blocked | offline
    faceCount: 1,
    micLevel: 0,
    note: '',
  });

  const serverOffsetMsRef = useRef(0);
  const lastBlurLogRef = useRef(0);
  const lastCopyLogRef = useRef(0);
  const attemptIdRef = useRef(null);
  const finalizedRef = useRef(false);
  const proctorVideoRef = useRef(null);
  const proctorStreamRef = useRef(null);
  const proctorAudioRef = useRef(null);

  const recordMonitoringEvent = useCallback((eventType, details, alertMessage, snapshotBase64 = null) => {
    const attemptId = attemptIdRef.current;
    if (!attemptId || finalizedRef.current) return;

    setWarningCount((c) => c + 1);
    setWarningAlert(alertMessage);

    attemptsApi.logActivity(attemptId, eventType, details, snapshotBase64).catch(() => {
      // If the attempt was just finalized, ignore trailing monitoring writes.
    });
  }, []);

  useEffect(() => {
    let active = true;
    attemptsApi
      .start(Number(examinationId))
      .then((data) => {
        if (!active) return;
        setSession(data);
        attemptIdRef.current = data.attemptId;
        serverOffsetMsRef.current = Date.parse(data.serverUtcNow) - Date.now();

        const initialAnswers = {};
        data.questions.forEach((q) => {
          if (q.selectedOptionId) {
            initialAnswers[q.questionId] = q.selectedOptionId;
          }
        });
        setAnswers(initialAnswers);

        const initialRemaining = Math.max(
          0,
          Math.floor((Date.parse(data.effectiveEndUtc) - (Date.now() + serverOffsetMsRef.current)) / 1000)
        );
        setRemainingSeconds(initialRemaining);
      })
      .catch((err) => {
        if (active) setError(err.message || 'Unable to open examination.');
      });

    return () => {
      active = false;
    };
  }, [examinationId]);

  const finalizeLocally = useCallback(async (attemptId, examId) => {
    finalizedRef.current = true;
    setConfirmOpen(false);
    if (document.fullscreenElement && document.exitFullscreen) {
      document.exitFullscreen().catch(() => {});
    }
    try {
      await attemptsApi.getSession(attemptId).catch(() => {});
      const list = await resultsApi.list(examId).catch(() => []);
      const matched = list.find((r) => r.examAttemptId === attemptId) || null;
      setSubmittedSummary({
        status: 'AutoFinalized',
        resultsPublished: Boolean(matched),
        result: matched,
      });
    } catch {
      setSubmittedSummary({
        status: 'AutoFinalized',
        resultsPublished: false,
        result: null,
      });
    }
  }, []);

  // Authoritative server-synced countdown timer
  useEffect(() => {
    if (!session || submittedSummary) return;

    const timer = setInterval(() => {
      const serverNow = Date.now() + serverOffsetMsRef.current;
      const secs = Math.max(0, Math.floor((Date.parse(session.effectiveEndUtc) - serverNow) / 1000));
      setRemainingSeconds(secs);

      if (secs === 0 && !finalizedRef.current) {
        clearInterval(timer);
        setTimeout(() => {
          finalizeLocally(session.attemptId, session.examinationId);
        }, 1200);
      }
    }, 1000);

    return () => clearInterval(timer);
  }, [session, submittedSummary, finalizeLocally]);

  // Best-effort browser monitoring + clipboard scrambling on copy
  useEffect(() => {
    if (!session || submittedSummary) return;

    function onVisibilityChange() {
      if (document.hidden) {
        recordMonitoringEvent(
          'TabSwitch',
          'Browser tab hidden / switched away',
          'Warning: Tab switching detected and recorded in the monitoring log!'
        );
      }
    }

    function onWindowBlur() {
      const now = Date.now();
      if (now - lastBlurLogRef.current < 800 || document.hidden) return;
      lastBlurLogRef.current = now;
      recordMonitoringEvent(
        'FocusLoss',
        'Exam window lost focus',
        'Warning: Window focus loss detected (e.g., switching apps or screen capture) and recorded!'
      );
    }

    function onFullscreenChange() {
      const fs = Boolean(document.fullscreenElement);
      setIsFullscreen(fs);
      if (!fs) {
        recordMonitoringEvent(
          'FullscreenExit',
          'Applicant exited fullscreen mode',
          'Warning: You exited fullscreen mode. This event has been logged — please re-enter fullscreen.'
        );
      }
    }

    function handleBlockedCopy(source, clipboardData) {
      const now = Date.now();
      if (now - lastCopyLogRef.current < 350) return;
      lastCopyLogRef.current = now;

      const scrambled = generateRandomGibberish(72);
      if (clipboardData) {
        clipboardData.setData('text/plain', scrambled);
      } else if (navigator.clipboard?.writeText) {
        navigator.clipboard.writeText(scrambled).catch(() => {});
      }

      recordMonitoringEvent(
        'CopyAttempt',
        `Blocked ${source} attempt and replaced clipboard with random characters`,
        'Security Alert: Copying exam content is prohibited! Clipboard was scrambled and this incident has been saved to the database.'
      );
    }

    function onCopyOrCut(e) {
      e.preventDefault();
      handleBlockedCopy(e.type, e.clipboardData);
    }

    function onKeyDown(e) {
      const key = e.key?.toLowerCase();
      if ((e.ctrlKey || e.metaKey) && (key === 'c' || key === 'x')) {
        e.preventDefault();
        handleBlockedCopy(`shortcut(${e.ctrlKey ? 'Ctrl' : 'Cmd'}+${key.toUpperCase()})`, null);
      }
    }

    function onPaste(e) {
      e.preventDefault();
      recordMonitoringEvent(
        'PasteAttempt',
        'Blocked paste action during examination',
        'Warning: Pasting content is disabled and this attempt has been recorded.'
      );
    }

    function onContextMenu(e) {
      e.preventDefault();
      recordMonitoringEvent(
        'ContextMenuAttempt',
        'Blocked right-click context menu',
        'Warning: Right-click is disabled during the examination and has been logged.'
      );
    }

    function onKeyUp(e) {
      if (e.key === 'PrintScreen') {
        recordMonitoringEvent(
          'PrintScreenAttempt',
          'PrintScreen key detected',
          'Warning: Screen capture attempt detected and recorded!'
        );
      }
    }

    document.addEventListener('visibilitychange', onVisibilityChange);
    window.addEventListener('blur', onWindowBlur);
    document.addEventListener('fullscreenchange', onFullscreenChange);
    document.addEventListener('copy', onCopyOrCut);
    document.addEventListener('cut', onCopyOrCut);
    document.addEventListener('paste', onPaste);
    document.addEventListener('contextmenu', onContextMenu);
    window.addEventListener('keydown', onKeyDown);
    window.addEventListener('keyup', onKeyUp);

    return () => {
      document.removeEventListener('visibilitychange', onVisibilityChange);
      window.removeEventListener('blur', onWindowBlur);
      document.removeEventListener('fullscreenchange', onFullscreenChange);
      document.removeEventListener('copy', onCopyOrCut);
      document.removeEventListener('cut', onCopyOrCut);
      document.removeEventListener('paste', onPaste);
      document.removeEventListener('contextmenu', onContextMenu);
      window.removeEventListener('keydown', onKeyDown);
      window.removeEventListener('keyup', onKeyUp);
    };
  }, [session, submittedSummary, recordMonitoringEvent]);

  // Camera & Microphone AI Proctoring loop (when enabled for this examination).
  useEffect(() => {
    if (!session || submittedSummary || !session.requireAiProctoring) {
      if (proctorAudioRef.current) {
        proctorAudioRef.current.destroy();
        proctorAudioRef.current = null;
      }
      stopMediaStream(proctorStreamRef.current);
      proctorStreamRef.current = null;
      return undefined;
    }

    let cancelled = false;
    let tickTimer = null;
    let inFlight = false;
    let lastMuteLogAt = 0;
    let lastOfflineLogAt = 0;

    const resumeAudioOnGesture = () => {
      proctorAudioRef.current?.resumeIfSuspended?.();
    };
    window.addEventListener('pointerdown', resumeAudioOnGesture, { passive: true });
    window.addEventListener('keydown', resumeAudioOnGesture, { passive: true });

    const alertMessages = {
      NoFaceDetected: 'Proctoring Alert: Your face is not visible in the camera! Stay centered.',
      MultipleFaces: 'Proctoring Alert: Multiple faces detected in webcam frame!',
      LookingAway: 'Proctoring Alert: Looking away from screen for too long was detected!',
      PhoneDetected: 'Proctoring Alert: Smartphone/unwanted device detected in camera frame!',
      VoiceDetected: 'Proctoring Alert: Human speech or background talking detected via microphone!',
      CameraOrMicBlocked: 'Proctoring Alert: Camera or microphone feed was muted/blocked!',
    };

    async function startProctoring() {
      setProctorStatus((p) => ({ ...p, state: 'connecting', note: 'Starting camera & mic...' }));
      try {
        const stream = await navigator.mediaDevices.getUserMedia({
          video: { width: { ideal: 640 }, height: { ideal: 480 }, facingMode: 'user' },
          audio: { echoCancellation: true, noiseSuppression: true },
        });
        if (cancelled) {
          stopMediaStream(stream);
          return;
        }

        proctorStreamRef.current = stream;
        if (proctorVideoRef.current) {
          proctorVideoRef.current.srcObject = stream;
          await proctorVideoRef.current.play().catch(() => {});
        }

        proctorAudioRef.current = createAudioCapturePipeline(stream, (lvl) => {
          if (!cancelled) {
            setProctorStatus((prev) => (prev.micLevel === lvl ? prev : { ...prev, micLevel: lvl }));
          }
        });

        stream.getTracks().forEach((track) => {
          track.onended = () => {
            if (!cancelled && !finalizedRef.current) {
              if (track.kind === 'video' && tickTimer) {
                clearInterval(tickTimer);
                tickTimer = null;
              }
              setProctorStatus((prev) => ({ ...prev, state: 'blocked', note: `${track.kind} ended mid-exam` }));
              recordMonitoringEvent(
                'CameraOrMicBlocked',
                `${track.kind} stream was stopped during active exam.`,
                alertMessages.CameraOrMicBlocked
              );
            }
          };
          track.onmute = () => {
            const now = Date.now();
            if (!cancelled && !finalizedRef.current && now - lastMuteLogAt >= 10000) {
              lastMuteLogAt = now;
              recordMonitoringEvent(
                'CameraOrMicBlocked',
                `${track.kind} input muted during active exam.`,
                alertMessages.CameraOrMicBlocked
              );
            }
          };
        });

        setProctorStatus((p) => ({ ...p, state: 'active', note: 'Live Camera & Mic Active' }));

        tickTimer = setInterval(async () => {
          if (cancelled || finalizedRef.current || inFlight) return;
          if (!proctorVideoRef.current) return;
          inFlight = true;
          try {
            const frameBlob = await captureVideoFrameBlob(proctorVideoRef.current);
            const audioBlob = proctorAudioRef.current?.extractRecentWavBlob?.() || null;
            if (!frameBlob) return;

            const result = await proctoringApi.analyzeTick(session.attemptId, frameBlob, audioBlob);
            if (cancelled || finalizedRef.current) return;

            setProctorStatus((prev) => ({
              ...prev,
              state: result.telemetry?.cameraBlocked ? 'blocked' : 'active',
              faceCount: result.telemetry?.faceCount ?? prev.faceCount,
              note:
                result.telemetry?.faceCount === 1
                  ? 'Face verified • Mic active'
                  : `Faces visible: ${result.telemetry?.faceCount ?? 0}`,
            }));

            for (const v of result.violations || []) {
              recordMonitoringEvent(
                v.eventType,
                v.details,
                alertMessages[v.eventType] || v.details,
                v.snapshotBase64 || null
              );
            }
          } catch {
            if (!cancelled) {
              setProctorStatus((prev) => ({
                ...prev,
                state: 'offline',
                note: 'Python AI service unreachable (:8000)',
              }));
              const now = Date.now();
              if (!finalizedRef.current && now - lastOfflineLogAt >= 30000) {
                lastOfflineLogAt = now;
                recordMonitoringEvent(
                  'CameraOrMicBlocked',
                  'AI proctoring service (:8000) unreachable during active exam.',
                  'Warning: AI proctoring service is unreachable. This interruption has been logged.'
                );
              }
            }
          } finally {
            inFlight = false;
          }
        }, 1600);
      } catch (err) {
        if (!cancelled) {
          setProctorStatus({
            state: 'blocked',
            faceCount: 0,
            micLevel: 0,
            note: err?.message || 'Camera/Mic blocked',
          });
          recordMonitoringEvent(
            'CameraOrMicBlocked',
            `Student failed or denied Camera/Microphone access: ${err?.message || 'Permission denied'}`,
            alertMessages.CameraOrMicBlocked
          );
        }
      }
    }

    startProctoring();

    return () => {
      cancelled = true;
      window.removeEventListener('pointerdown', resumeAudioOnGesture);
      window.removeEventListener('keydown', resumeAudioOnGesture);
      if (tickTimer) clearInterval(tickTimer);
      if (proctorAudioRef.current) {
        proctorAudioRef.current.destroy();
        proctorAudioRef.current = null;
      }
      stopMediaStream(proctorStreamRef.current);
      proctorStreamRef.current = null;
    };
  }, [session, submittedSummary, recordMonitoringEvent]);

  async function selectOption(questionId, optionId) {
    if (!session || finalizedRef.current) return;

    setAnswers((prev) => ({ ...prev, [questionId]: optionId }));
    setSaveNote('Saving...');
    try {
      await attemptsApi.saveAnswer(session.attemptId, questionId, optionId);
      setSaveNote('Saved');
    } catch (err) {
      if (err.status === 409) {
        await finalizeLocally(session.attemptId, session.examinationId);
      } else {
        setError(err.message);
      }
    }
  }

  async function handleManualSubmit() {
    if (!session || submitting) return;
    setSubmitting(true);
    setError('');
    try {
      const response = await attemptsApi.submit(session.attemptId);
      finalizedRef.current = true;
      setConfirmOpen(false);
      setSubmittedSummary(response);
      if (document.fullscreenElement && document.exitFullscreen) {
        document.exitFullscreen().catch(() => {});
      }
    } catch (err) {
      setConfirmOpen(false);
      if (err.status === 409) {
        await finalizeLocally(session.attemptId, session.examinationId);
      } else {
        setError(err.message);
      }
    } finally {
      setSubmitting(false);
    }
  }

  async function enterFullscreen() {
    if (document.documentElement.requestFullscreen) {
      await document.documentElement.requestFullscreen().catch(() => {});
    }
  }

  if (error && !session) {
    return (
      <div className="main-content">
        <div className="alert alert-error">{error}</div>
        <button type="button" className="btn btn-student" onClick={() => navigate('/student/exams')}>
          Back to Assigned Exams
        </button>
      </div>
    );
  }

  if (!session) {
    return <div className="main-content">Starting examination session...</div>;
  }

  if (submittedSummary) {
    return (
      <div className="main-content" style={{ maxWidth: '640px' }}>
        <div className="card">
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.6rem', color: 'var(--success)' }}>
            <CheckCircle2 size={28} />
            <h1 style={{ margin: 0 }}>
              {submittedSummary.status === 'AutoFinalized'
                ? 'Examination Time Expired (Auto-Finalized)'
                : 'Examination Submitted Successfully'}
            </h1>
          </div>
          <p style={{ color: 'var(--text-muted)' }}>
            Your answers have been recorded and evaluated by the server.
          </p>

          {submittedSummary.resultsPublished && submittedSummary.result ? (
            <div className="card" style={{ background: 'var(--surface-alt)' }}>
              <div><strong>Score:</strong> {submittedSummary.result.obtainedMarks} / {submittedSummary.result.totalMarks}</div>
              <div><strong>Percentage:</strong> {submittedSummary.result.percentage}%</div>
              <div style={{ marginTop: '0.4rem' }}>
                <span className={`badge ${submittedSummary.result.isPassed ? 'badge-success' : 'badge-danger'}`}>
                  {submittedSummary.result.isPassed ? 'PASSED' : 'FAILED'}
                </span>
              </div>
            </div>
          ) : (
            <div className="alert alert-info">
              Results will appear under &ldquo;My Results&rdquo; once published by your examiner.
            </div>
          )}

          <div className="row-actions">
            <button type="button" className="btn btn-student" onClick={() => navigate('/student/exams')}>
              Back to Exams
            </button>
            <button type="button" className="btn btn-outline" onClick={() => navigate('/student/results')}>
              View My Results
            </button>
          </div>
        </div>
      </div>
    );
  }

  const questions = session.questions;
  const currentQuestion = questions[currentIndex];
  const answeredCount = questions.filter((q) => Boolean(answers[q.questionId])).length;
  const watermarkText = `${user?.email || 'student'} • Attempt #${session.attemptId}`;

  return (
    <div className="exam-runner-shell no-select">
      <div className="exam-watermark" aria-hidden="true">
        {Array.from({ length: 12 }).map((_, idx) => (
          <div key={idx}>{watermarkText}</div>
        ))}
      </div>

      <header className="exam-header">
        <div>
          <strong style={{ fontSize: '1.08rem' }}>{session.title}</strong>
          <div style={{ fontSize: '0.82rem', color: '#cbd5e1' }}>
            {session.subjectName} • {answeredCount}/{questions.length} Answered {saveNote && `• ${saveNote}`}
          </div>
        </div>

        <div className="row-actions" style={{ alignItems: 'center' }}>
          {!isFullscreen && (
            <button type="button" className="btn btn-outline btn-sm" onClick={enterFullscreen}>
              <Maximize2 size={14} /> Enter Fullscreen
            </button>
          )}
          <div className={`timer-pill ${remainingSeconds <= 60 ? 'urgent' : ''}`}>
            <Clock size={16} />
            <span>{formatCountdown(remainingSeconds)}</span>
          </div>
          <button type="button" className="btn btn-student" onClick={() => setConfirmOpen(true)}>
            <Send size={15} /> Submit Exam
          </button>
        </div>
      </header>

      <div style={{ maxWidth: '1200px', width: '100%', margin: '1rem auto 0', padding: '0 1.25rem', zIndex: 60 }}>
        {error && <div className="alert alert-error">{error}</div>}
        {warningAlert && (
          <div className="alert alert-error" role="alert">
            <div style={{ display: 'flex', alignItems: 'center', gap: '0.6rem' }}>
              <AlertTriangle size={20} />
              <div>
                <strong>Monitoring Alert (#{warningCount}):</strong> {warningAlert}
              </div>
            </div>
            <button type="button" className="btn btn-outline btn-sm" onClick={() => setWarningAlert('')}>
              Dismiss
            </button>
          </div>
        )}
      </div>

      <div className="exam-body">
        <section className="card">
          <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '0.75rem' }}>
            <span className="badge badge-info">
              Question {currentIndex + 1} of {questions.length}
            </span>
            <span className="badge badge-primary">
              {currentQuestion.marks} Marks • {currentQuestion.difficulty}
            </span>
          </div>

          <h2 style={{ marginTop: 0, fontSize: '1.15rem' }}>{currentQuestion.questionText}</h2>

          <div style={{ marginTop: '1rem' }}>
            {currentQuestion.options.map((opt) => {
              const isSelected = answers[currentQuestion.questionId] === opt.id;
              return (
                <label
                  key={opt.id}
                  className={`option-item ${isSelected ? 'selected' : ''}`}
                >
                  <input
                    type="radio"
                    name={`question-${currentQuestion.questionId}`}
                    checked={isSelected}
                    onChange={() => selectOption(currentQuestion.questionId, opt.id)}
                    style={{ width: 'auto', marginTop: '0.2rem' }}
                  />
                  <span>
                    <strong>{String.fromCharCode(64 + opt.optionOrder)}.</strong> {opt.optionText}
                  </span>
                </label>
              );
            })}
          </div>

          <div style={{ display: 'flex', justifyContent: 'space-between', marginTop: '1.25rem' }}>
            <button
              type="button"
              className="btn btn-outline"
              disabled={currentIndex === 0}
              onClick={() => setCurrentIndex((i) => i - 1)}
            >
              Previous
            </button>
            <button
              type="button"
              className="btn btn-student"
              disabled={currentIndex === questions.length - 1}
              onClick={() => setCurrentIndex((i) => i + 1)}
            >
              Next Question
            </button>
          </div>
        </section>

        <aside className="card" style={{ height: 'fit-content' }}>
          {session.requireAiProctoring && (
            <div className="proctor-panel">
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '0.5rem' }}>
                <span style={{ fontWeight: 700, fontSize: '0.84rem', display: 'inline-flex', alignItems: 'center', gap: '0.35rem' }}>
                  <Camera size={14} /> AI Proctoring
                </span>
                <span
                  className={`badge ${
                    proctorStatus.state === 'active'
                      ? 'badge-success'
                      : proctorStatus.state === 'blocked'
                      ? 'badge-danger'
                      : 'badge-warning'
                  }`}
                >
                  {proctorStatus.state === 'active'
                    ? 'Active'
                    : proctorStatus.state === 'blocked'
                    ? 'Blocked'
                    : proctorStatus.state === 'offline'
                    ? 'AI Offline'
                    : 'Connecting'}
                </span>
              </div>
              <video ref={proctorVideoRef} muted autoPlay playsInline className="proctor-video" />
              <div style={{ marginTop: '0.5rem', fontSize: '0.78rem', color: 'var(--text-muted)' }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: '0.3rem', fontWeight: 600 }}>
                  <Mic size={13} /> Mic Input Level
                </div>
                <div className="mic-meter-track">
                  <div className="mic-meter-fill" style={{ width: `${proctorStatus.micLevel}%` }} />
                </div>
                {proctorStatus.note && <div style={{ marginTop: '0.35rem' }}>{proctorStatus.note}</div>}
              </div>
            </div>
          )}

          <h3 style={{ marginTop: 0 }}>Question Palette</h3>
          <div className="palette-grid">
            {questions.map((q, idx) => {
              const isAnswered = Boolean(answers[q.questionId]);
              const isCurrent = idx === currentIndex;
              return (
                <button
                  key={q.questionId}
                  type="button"
                  className={`palette-btn ${isAnswered ? 'answered' : ''} ${isCurrent ? 'current' : ''}`}
                  onClick={() => setCurrentIndex(idx)}
                >
                  {idx + 1}
                </button>
              );
            })}
          </div>
          <div style={{ marginTop: '1rem', fontSize: '0.84rem', color: 'var(--text-muted)' }}>
            <div>Green = Answered ({answeredCount})</div>
            <div>White = Unanswered ({questions.length - answeredCount})</div>
            <div style={{ marginTop: '0.5rem' }}>Monitoring Signals Logged: <strong>{warningCount}</strong></div>
          </div>
        </aside>
      </div>

      {confirmOpen && (
        <div className="modal-backdrop">
          <div className="modal" style={{ maxWidth: '460px' }}>
            <div className="modal-header">
              <h2>Confirm Submission</h2>
              <button type="button" className="btn btn-outline btn-sm" onClick={() => setConfirmOpen(false)}>
                Close
              </button>
            </div>
            <p>
              You have answered <strong>{answeredCount}</strong> out of <strong>{questions.length}</strong> questions.
              Unanswered questions receive 0 marks. Once submitted, you cannot change your answers.
            </p>
            <div className="row-actions" style={{ justifyContent: 'flex-end' }}>
              <button type="button" className="btn btn-outline" onClick={() => setConfirmOpen(false)}>
                Continue Exam
              </button>
              <button type="button" className="btn btn-student" disabled={submitting} onClick={handleManualSubmit}>
                {submitting ? 'Submitting...' : 'Yes, Submit Final Answers'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
