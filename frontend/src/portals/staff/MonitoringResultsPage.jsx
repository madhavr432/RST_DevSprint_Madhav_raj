import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { examinationsApi, monitoringApi, resultsApi } from '../../api/client';
import { formatLocalDateTime } from '../../utils/dateTime';
import { AttemptReviewModal } from '../../components/AttemptReviewModal';
import { AuthorizedSnapshot } from '../../components/AuthorizedSnapshot';

export function MonitoringResultsPage() {
  const [searchParams] = useSearchParams();
  const [exams, setExams] = useState([]);
  const [selectedExamId, setSelectedExamId] = useState(searchParams.get('examId') || '');
  const [results, setResults] = useState([]);
  const [report, setReport] = useState(null);
  const [reviewAttemptId, setReviewAttemptId] = useState(null);
  const [error, setError] = useState('');

  useEffect(() => {
    examinationsApi
      .list()
      .then((list) => {
        setExams(list);
      })
      .catch((err) => setError(err.message));
  }, []);

  useEffect(() => {
    if (exams.length === 0) return;
    const paramId = searchParams.get('examId');
    if (paramId && exams.some((e) => String(e.id) === paramId)) {
      setSelectedExamId(paramId);
    } else if (!selectedExamId) {
      const withAttempts = exams.find((e) => e.attemptCount > 0) || exams[0];
      setSelectedExamId(String(withAttempts.id));
    }
  }, [exams, searchParams, selectedExamId]);

  useEffect(() => {
    if (!selectedExamId) return;
    let active = true;
    setError('');
    Promise.all([
      resultsApi.list(selectedExamId),
      monitoringApi.examReport(selectedExamId),
    ])
      .then(([res, rep]) => {
        if (!active) return;
        setResults(res);
        setReport(rep);
      })
      .catch((err) => {
        if (active) setError(err.message);
      });
    return () => {
      active = false;
    };
  }, [selectedExamId]);

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>Results &amp; Browser Activity Monitoring</h1>
          <p>Inspect evaluated scores, pass/fail outcomes, and student-wise monitoring signals.</p>
        </div>
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.3rem', minWidth: '280px' }}>
          <label
            htmlFor="monitoring-exam-select"
            style={{ fontSize: '0.78rem', fontWeight: 700, textTransform: 'uppercase', letterSpacing: '0.04em', color: 'var(--text-muted)' }}
          >
            Choose Examination
          </label>
          <select
            id="monitoring-exam-select"
            className="select-input"
            value={selectedExamId}
            onChange={(e) => setSelectedExamId(e.target.value)}
          >
            {exams.length === 0 && <option value="">No examinations available</option>}
            {exams.map((ex) => (
              <option key={ex.id} value={ex.id}>
                {ex.title} ({ex.attemptCount} {ex.attemptCount === 1 ? 'attempt' : 'attempts'})
              </option>
            ))}
          </select>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      <div className="card">
        <h2 style={{ marginTop: 0 }}>Examination Results</h2>
        {results.length === 0 ? (
          <p style={{ color: 'var(--text-muted)' }}>No evaluated submissions for this examination yet.</p>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Student</th>
                  <th>Score</th>
                  <th>Percentage</th>
                  <th>Outcome</th>
                  <th>Attempt Status</th>
                  <th>Submitted</th>
                  <th>Review</th>
                </tr>
              </thead>
              <tbody>
                {results.map((r) => (
                  <tr key={r.id}>
                    <td>
                      <strong>{r.studentName}</strong>
                      <div style={{ fontSize: '0.82rem', color: 'var(--text-muted)' }}>{r.studentEmail}</div>
                    </td>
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
                        Review Paper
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

      {report && (
        <>
          <div className="card">
            <h2 style={{ marginTop: 0 }}>Student-Wise Activity Counts</h2>
            {report.summaries.length === 0 ? (
              <p style={{ color: 'var(--text-muted)' }}>No student attempts recorded for this exam yet.</p>
            ) : (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Student</th>
                      <th>Status</th>
                      <th>Tab Switch</th>
                      <th>Fullscreen Exit</th>
                      <th>Copy / Paste</th>
                      <th>Focus Loss</th>
                      <th>Context Menu</th>
                      <th>Camera AI</th>
                      <th>Mic Voice</th>
                      <th>Total Signals</th>
                    </tr>
                  </thead>
                  <tbody>
                    {report.summaries.map((s) => (
                      <tr key={s.attemptId}>
                        <td>
                          <strong>{s.studentName}</strong>
                          <div style={{ fontSize: '0.82rem', color: 'var(--text-muted)' }}>{s.studentEmail}</div>
                        </td>
                        <td><span className="badge badge-info">{s.attemptStatus}</span></td>
                        <td>{s.tabSwitchCount}</td>
                        <td>{s.fullscreenExitCount}</td>
                        <td>{s.copyAttemptCount + s.pasteAttemptCount}</td>
                        <td>{s.focusLossCount}</td>
                        <td>{s.contextMenuAttemptCount}</td>
                        <td>{s.cameraViolationCount ?? 0}</td>
                        <td>{s.audioViolationCount ?? 0}</td>
                        <td>
                          <span className={`badge ${s.totalEvents > 0 ? 'badge-warning' : 'badge-success'}`}>
                            {s.totalEvents}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="card">
            <h2 style={{ marginTop: 0 }}>Detailed Activity Timeline (Best-Effort Review Signals)</h2>
            {report.logs.length === 0 ? (
              <p style={{ color: 'var(--text-muted)' }}>No suspicious browser events recorded.</p>
            ) : (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Timestamp (Local)</th>
                      <th>Student</th>
                      <th>Event Type</th>
                      <th>Details</th>
                      <th>Snapshot</th>
                    </tr>
                  </thead>
                  <tbody>
                    {report.logs.map((log) => (
                      <tr key={log.id}>
                        <td className="nowrap">{formatLocalDateTime(log.occurredAtUtc)}</td>
                        <td className="nowrap">{log.studentName}</td>
                        <td className="nowrap"><span className="badge badge-warning">{log.eventType}</span></td>
                        <td>{log.details || '—'}</td>
                        <td className="nowrap">
                          <AuthorizedSnapshot
                            snapshotUrl={log.snapshotUrl}
                            alt={`${log.studentName} ${log.eventType}`}
                          />
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
}
