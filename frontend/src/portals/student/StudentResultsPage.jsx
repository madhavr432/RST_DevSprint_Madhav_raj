import { useEffect, useState } from 'react';
import { resultsApi } from '../../api/client';
import { formatLocalDateTime } from '../../utils/dateTime';
import { AttemptReviewModal } from '../../components/AttemptReviewModal';

export function StudentResultsPage() {
  const [results, setResults] = useState([]);
  const [reviewAttemptId, setReviewAttemptId] = useState(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    resultsApi
      .list()
      .then(setResults)
      .catch((err) => setError(err.message))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return <div>Loading results...</div>;

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>My Published Results</h1>
          <p>Scores and pass/fail status for examinations whose results have been published.</p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      <div className="card">
        {results.length === 0 ? (
          <p style={{ margin: 0, color: 'var(--text-muted)' }}>No published results are available yet.</p>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Examination</th>
                  <th>Subject</th>
                  <th>Marks</th>
                  <th>Percentage</th>
                  <th>Status</th>
                  <th>Attempt Type</th>
                  <th>Submitted</th>
                  <th>Review</th>
                </tr>
              </thead>
              <tbody>
                {results.map((r) => (
                  <tr key={r.id}>
                    <td><strong>{r.examinationTitle}</strong></td>
                    <td>{r.subjectName}</td>
                    <td className="nowrap">{r.obtainedMarks} / {r.totalMarks} (Pass: {r.passingMarks})</td>
                    <td className="nowrap" style={{ fontWeight: 700 }}>{r.percentage}%</td>
                    <td className="nowrap">
                      <span className={`badge ${r.isPassed ? 'badge-success' : 'badge-danger'}`}>
                        {r.isPassed ? 'Passed' : 'Failed'}
                      </span>
                    </td>
                    <td className="nowrap"><span className="badge badge-info">{r.attemptStatus}</span></td>
                    <td className="nowrap">{formatLocalDateTime(r.submittedAtUtc)}</td>
                    <td className="nowrap">
                      <button
                        type="button"
                        className="btn btn-outline btn-sm"
                        onClick={() => setReviewAttemptId(r.examAttemptId)}
                      >
                        Review Answers
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <AttemptReviewModal attemptId={reviewAttemptId} onClose={() => setReviewAttemptId(null)} />
    </div>
  );
}
