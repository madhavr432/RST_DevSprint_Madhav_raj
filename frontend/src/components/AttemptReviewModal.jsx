import { useEffect, useState } from 'react';
import { resultsApi } from '../api/client';

export function AttemptReviewModal({ attemptId, onClose }) {
  const [review, setReview] = useState(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    if (!attemptId) {
      setReview(null);
      return;
    }
    setReview(null);
    setLoading(true);
    setError('');
    resultsApi
      .review(attemptId)
      .then(setReview)
      .catch((err) => setError(err.message))
      .finally(() => setLoading(false));
  }, [attemptId]);

  if (!attemptId) return null;

  return (
    <div className="modal-backdrop">
      <div className="modal modal-wide">
        <div className="modal-header">
          <h2>Answer Review</h2>
          <button type="button" className="btn btn-outline btn-sm" onClick={onClose}>
            Close
          </button>
        </div>

        {loading && <p>Loading question breakdown...</p>}
        {error && <div className="alert alert-error">{error}</div>}

        {!loading && review && (
          <>
            <div className="card" style={{ background: 'var(--surface-alt)', marginBottom: '1rem' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: '0.5rem' }}>
                <div>
                  <strong>{review.summary.examinationTitle}</strong>
                  <div style={{ fontSize: '0.85rem', color: 'var(--text-muted)' }}>
                    {review.summary.studentName} ({review.summary.studentEmail})
                  </div>
                </div>
                <div style={{ textAlign: 'right' }}>
                  <strong>
                    Score: {review.summary.obtainedMarks} / {review.summary.totalMarks} ({review.summary.percentage}%)
                  </strong>
                  <div>
                    <span className={`badge ${review.summary.isPassed ? 'badge-success' : 'badge-danger'}`}>
                      {review.summary.isPassed ? 'Passed' : 'Failed'}
                    </span>
                  </div>
                </div>
              </div>
            </div>

            {review.questions.map((q) => {
              const badgeClass =
                q.status === 'Correct'
                  ? 'badge-success'
                  : q.status === 'Incorrect'
                  ? 'badge-danger'
                  : 'badge-warning';

              return (
                <div key={q.questionId} className="card" style={{ marginBottom: '0.9rem' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', gap: '0.5rem', marginBottom: '0.45rem' }}>
                    <span className="badge badge-info">Question {q.questionOrder}</span>
                    <span className={`badge ${badgeClass}`}>
                      {q.status} ({q.earnedMarks} / {q.maxMarks} marks)
                    </span>
                  </div>
                  <p style={{ margin: '0 0 0.75rem', fontWeight: 600 }}>{q.questionText}</p>

                  <div style={{ display: 'grid', gap: '0.4rem' }}>
                    {q.options.map((opt) => {
                      let border = '1px solid var(--border)';
                      let bg = 'var(--surface-alt)';
                      if (opt.isCorrect) {
                        border = '1.5px solid var(--success)';
                        bg = 'var(--success-soft)';
                      } else if (opt.isSelected && !opt.isCorrect) {
                        border = '1.5px solid var(--danger)';
                        bg = 'var(--danger-soft)';
                      }

                      return (
                        <div
                          key={opt.id}
                          style={{
                            padding: '0.5rem 0.75rem',
                            borderRadius: '8px',
                            border,
                            background: bg,
                            display: 'flex',
                            justifyContent: 'space-between',
                            alignItems: 'center',
                            gap: '0.5rem',
                            fontSize: '0.9rem',
                          }}
                        >
                          <span>
                            <strong>{String.fromCharCode(64 + opt.optionOrder)}.</strong> {opt.optionText}
                          </span>
                          <span style={{ display: 'flex', gap: '0.35rem', flexShrink: 0 }}>
                            {opt.isSelected && <span className="badge badge-info">Your Answer</span>}
                            {opt.isCorrect && <span className="badge badge-success">Correct Answer</span>}
                          </span>
                        </div>
                      );
                    })}
                  </div>
                </div>
              );
            })}
          </>
        )}
      </div>
    </div>
  );
}
