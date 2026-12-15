import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { dashboardApi } from '../../api/client';
import { useAuth } from '../../context/AuthContext';
import { formatLocalDateTime } from '../../utils/dateTime';

export function StaffDashboardPage() {
  const { user } = useAuth();
  const [summary, setSummary] = useState(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    dashboardApi
      .summary()
      .then(setSummary)
      .catch((err) => setError(err.message))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return <div>Loading dashboard...</div>;
  if (error) return <div className="alert alert-error">{error}</div>;
  if (!summary) return null;

  const isAdmin = user?.role === 'Administrator';
  const ac = summary.activityCounts;

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>{isAdmin ? 'Administrator Dashboard' : 'Examiner Dashboard'}</h1>
          <p>
            {isAdmin
              ? 'Platform-wide summary of users, scheduled examinations, results, and browser monitoring.'
              : 'Summary of your examinations, assigned students, results, and monitoring events.'}
          </p>
        </div>
      </div>

      <div className="stats-grid">
        <div className="stat-card">
          <div className="stat-label">{isAdmin ? 'Total Students' : 'Assigned Students'}</div>
          <div className="stat-value">{summary.totalStudents}</div>
        </div>
        {isAdmin && (
          <div className="stat-card">
            <div className="stat-label">Total Examiners</div>
            <div className="stat-value">{summary.totalExaminers}</div>
          </div>
        )}
        <div className="stat-card">
          <div className="stat-label">Total Exams</div>
          <div className="stat-value">{summary.totalExaminations}</div>
        </div>
        <div className="stat-card">
          <div className="stat-label">Upcoming</div>
          <div className="stat-value">{summary.upcomingExaminations}</div>
        </div>
        <div className="stat-card">
          <div className="stat-label">Active Now</div>
          <div className="stat-value" style={{ color: 'var(--success)' }}>{summary.activeExaminations}</div>
        </div>
        <div className="stat-card">
          <div className="stat-label">Completed</div>
          <div className="stat-value">{summary.completedExaminations}</div>
        </div>
      </div>

      <div className="card">
        <h2 style={{ marginTop: 0 }}>Browser Activity Signals Summary</h2>
        <div className="stats-grid">
          <div className="stat-card">
            <div className="stat-label">Tab Switches</div>
            <div className="stat-value">{ac.tabSwitch}</div>
          </div>
          <div className="stat-card">
            <div className="stat-label">Fullscreen Exits</div>
            <div className="stat-value">{ac.fullscreenExit}</div>
          </div>
          <div className="stat-card">
            <div className="stat-label">Copy / Paste</div>
            <div className="stat-value">{ac.copyAttempt + ac.pasteAttempt}</div>
          </div>
          <div className="stat-card">
            <div className="stat-label">Focus Losses</div>
            <div className="stat-value">{ac.focusLoss}</div>
          </div>
          <div className="stat-card">
            <div className="stat-label">Context Menu</div>
            <div className="stat-value">{ac.contextMenuAttempt}</div>
          </div>
        </div>

        <h3 style={{ margin: '0.5rem 0 0.75rem' }}>Student-Wise Activity Breakdown</h3>
        {summary.studentActivities.length === 0 ? (
          <p style={{ color: 'var(--text-muted)', marginBottom: 0 }}>No student attempts recorded yet.</p>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Student</th>
                  <th>Examination</th>
                  <th>Status</th>
                  <th>Tab Switches</th>
                  <th>Fullscreen Exits</th>
                  <th>Copy / Paste</th>
                  <th>Focus Losses</th>
                  <th>Context Menu</th>
                  <th>Total Signals</th>
                  <th>Last Event</th>
                  <th>Timeline</th>
                </tr>
              </thead>
              <tbody>
                {summary.studentActivities.map((sa) => (
                  <tr key={sa.attemptId}>
                    <td>
                      <strong>{sa.studentName}</strong>
                      <div style={{ fontSize: '0.82rem', color: 'var(--text-muted)' }}>{sa.studentEmail}</div>
                    </td>
                    <td>{sa.examinationTitle}</td>
                    <td><span className="badge badge-info">{sa.attemptStatus}</span></td>
                    <td>{sa.tabSwitchCount}</td>
                    <td>{sa.fullscreenExitCount}</td>
                    <td>{sa.copyAttemptCount + sa.pasteAttemptCount}</td>
                    <td>{sa.focusLossCount}</td>
                    <td>{sa.contextMenuAttemptCount}</td>
                    <td>
                      <span className={`badge ${sa.totalEvents > 0 ? 'badge-warning' : 'badge-success'}`}>
                        {sa.totalEvents}
                      </span>
                    </td>
                    <td style={{ fontSize: '0.84rem' }}>{formatLocalDateTime(sa.lastEventAtUtc)}</td>
                    <td>
                      <Link to={`/staff/monitoring?examId=${sa.examinationId}`} className="btn btn-outline btn-sm">
                        View Logs
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <div className="card">
        <h2 style={{ marginTop: 0 }}>Examination Participation &amp; Pass/Fail Summary</h2>
        {summary.examParticipation.length === 0 ? (
          <p style={{ color: 'var(--text-muted)' }}>No examinations created yet.</p>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Examination</th>
                  <th>Subject</th>
                  <th>Window</th>
                  <th>Published</th>
                  <th>Assigned</th>
                  <th>Attempted</th>
                  <th>Finalized</th>
                  <th>Passed / Failed</th>
                  <th>Avg %</th>
                </tr>
              </thead>
              <tbody>
                {summary.examParticipation.map((row) => (
                  <tr key={row.examinationId}>
                    <td><strong>{row.title}</strong></td>
                    <td>{row.subjectName}</td>
                    <td>
                      <span
                        className={`badge ${
                          row.scheduleStatus === 'Active'
                            ? 'badge-success'
                            : row.scheduleStatus === 'Upcoming'
                            ? 'badge-info'
                            : ''
                        }`}
                      >
                        {row.scheduleStatus}
                      </span>
                    </td>
                    <td>{row.isPublished ? 'Yes' : 'Draft'}</td>
                    <td>{row.assignedCount}</td>
                    <td>{row.attemptedCount}</td>
                    <td>{row.finalizedCount}</td>
                    <td>
                      <span className="badge badge-success">{row.passedCount} Pass</span>{' '}
                      <span className="badge badge-danger">{row.failedCount} Fail</span>
                    </td>
                    <td>{row.averagePercentage}%</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
