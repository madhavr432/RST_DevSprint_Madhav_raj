import { Link } from 'react-router-dom';
import { ShieldCheck, GraduationCap, ArrowRight } from 'lucide-react';

export function PortalGateway() {
  return (
    <div className="gateway-page">
      <div className="gateway-header">
        <span className="badge badge-primary">ExamSphere • Online Examination & Monitoring</span>
        <h1>Choose Your Portal</h1>
        <p>
          Two dedicated portals connected to a single authoritative ASP.NET Core &amp; PostgreSQL examination backend.
        </p>
      </div>

      <div className="gateway-grid">
        <div className="portal-card">
          <ShieldCheck size={34} color="#4f46e5" />
          <h2>Staff / Management Portal</h2>
          <p>
            For <strong>Administrators</strong> and <strong>Examiners</strong> to manage users, subjects, MCQ question
            banks, scheduled exams, results, and browser activity logs.
          </p>
          <Link to="/staff/login" className="btn btn-primary">
            Open Staff Portal <ArrowRight size={16} />
          </Link>
        </div>

        <div className="portal-card">
          <GraduationCap size={34} color="#0284c7" />
          <h2>Applicant / Student Portal</h2>
          <p>
            For <strong>Students</strong> to view assigned exams, attempt tests within server-enforced time windows,
            and review published results.
          </p>
          <Link to="/student/login" className="btn btn-student">
            Open Applicant Portal <ArrowRight size={16} />
          </Link>
        </div>
      </div>
    </div>
  );
}
