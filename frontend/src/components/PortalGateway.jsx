import { Link } from 'react-router-dom';
import { ShieldCheck, GraduationCap, ArrowRight } from 'lucide-react';

export function PortalGateway() {
  return (
    <div className="gateway-page">
      <div className="gateway-header">
        <span className="gateway-pill">ExamSphere • Online Examination &amp; Monitoring</span>
        <h1>Choose Your Portal</h1>
        <p>
          Two dedicated portals connected to a single authoritative ASP.NET Core &amp; PostgreSQL examination backend.
        </p>
      </div>

      <div className="gateway-grid">
        <div className="portal-card portal-card-staff">
          <div className="portal-icon-box portal-icon-staff">
            <ShieldCheck size={26} />
          </div>
          <h2>Staff / Management Portal</h2>
          <p>
            For <strong>Administrators</strong> and <strong>Examiners</strong> to manage users, subjects, MCQ question
            banks, scheduled exams, results, and browser activity logs.
          </p>
          <div className="portal-features">
            <span className="portal-feature-tag">Question Bank</span>
            <span className="portal-feature-tag">Exam Scheduling</span>
            <span className="portal-feature-tag">Activity Monitoring</span>
          </div>
          <Link to="/staff/login" className="btn btn-primary" style={{ marginTop: 'auto' }}>
            Open Staff Portal <ArrowRight size={16} />
          </Link>
        </div>

        <div className="portal-card portal-card-student">
          <div className="portal-icon-box portal-icon-student">
            <GraduationCap size={26} />
          </div>
          <h2>Applicant / Student Portal</h2>
          <p>
            For <strong>Students</strong> to view assigned exams, attempt tests within server-enforced time windows,
            and review published results.
          </p>
          <div className="portal-features">
            <span className="portal-feature-tag">Fullscreen Runner</span>
            <span className="portal-feature-tag">Server Timer Sync</span>
            <span className="portal-feature-tag">Answer Review</span>
          </div>
          <Link to="/student/login" className="btn btn-student" style={{ marginTop: 'auto' }}>
            Open Applicant Portal <ArrowRight size={16} />
          </Link>
        </div>
      </div>

      <div className="gateway-footer-note">
        Protected by role-isolated JWT authentication and server-authoritative timing.
      </div>
    </div>
  );
}
