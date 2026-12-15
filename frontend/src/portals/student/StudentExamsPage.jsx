import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Play, Clock, FileText } from 'lucide-react';
import { attemptsApi } from '../../api/client';
import { formatCountdown, formatLocalDateTime } from '../../utils/dateTime';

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
  const navigate = useNavigate();

  useEffect(() => {
    attemptsApi
      .assigned()
      .then(setExams)
      .catch((err) => setError(err.message))
      .finally(() => setLoading(false));
  }, []);

  async function enterExam(examinationId) {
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
              </span>
            </div>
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
