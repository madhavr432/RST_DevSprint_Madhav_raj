import { useState } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { ShieldCheck, GraduationCap, ArrowLeft } from 'lucide-react';
import { useAuth } from '../context/AuthContext';

export function PortalLogin({ portal }) {
  const isStaff = portal === 'staff';
  const { user, login } = useAuth();
  const navigate = useNavigate();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  if (user) {
    return <Navigate to={user.role === 'Student' ? '/student/exams' : '/staff/dashboard'} replace />;
  }

  async function handleSubmit(e) {
    e.preventDefault();
    setError('');
    setSubmitting(true);
    try {
      await login(email, password, portal);
      navigate(isStaff ? '/staff/dashboard' : '/student/exams', { replace: true });
    } catch (err) {
      setError(err.message || 'Login failed.');
    } finally {
      setSubmitting(false);
    }
  }

  function fillDemo(demoEmail, demoPassword) {
    setEmail(demoEmail);
    setPassword(demoPassword);
    setError('');
  }

  return (
    <div className={`auth-page ${isStaff ? 'staff-theme' : 'student-theme'}`}>
      <div className="auth-card">
        <Link to="/" className="btn btn-outline btn-sm" style={{ marginBottom: '1rem' }}>
          <ArrowLeft size={14} /> Switch Portal
        </Link>

        <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
          {isStaff ? <ShieldCheck size={26} color="#4f46e5" /> : <GraduationCap size={26} color="#0284c7" />}
          <h1>{isStaff ? 'Staff Portal Login' : 'Applicant Portal Login'}</h1>
        </div>
        <p className="auth-subtitle">
          {isStaff
            ? 'Sign in as Administrator or Examiner to manage examinations and monitoring.'
            : 'Sign in as Student to access your assigned examinations and published results.'}
        </p>

        {error && <div className="alert alert-error">{error}</div>}

        <form onSubmit={handleSubmit}>
          <div className="field">
            <label htmlFor="email">Email Address</label>
            <input
              id="email"
              type="email"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder={isStaff ? 'examiner@examsphere.local' : 'student1@examsphere.local'}
            />
          </div>

          <div className="field">
            <label htmlFor="password">Password</label>
            <input
              id="password"
              type="password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="Enter your password"
            />
          </div>

          <button
            type="submit"
            disabled={submitting}
            className={`btn ${isStaff ? 'btn-primary' : 'btn-student'}`}
            style={{ width: '100%', marginTop: '0.5rem' }}
          >
            {submitting ? 'Signing in...' : 'Sign In'}
          </button>
        </form>

        <div className="demo-box">
          <strong>Quick Fill Demo Accounts:</strong>
          <div className="demo-buttons">
            {isStaff ? (
              <>
                <button
                  type="button"
                  className="btn btn-outline btn-sm"
                  onClick={() => fillDemo('admin@examsphere.local', 'Admin@123')}
                >
                  Administrator
                </button>
                <button
                  type="button"
                  className="btn btn-outline btn-sm"
                  onClick={() => fillDemo('examiner@examsphere.local', 'Examiner@123')}
                >
                  Examiner
                </button>
              </>
            ) : (
              <>
                <button
                  type="button"
                  className="btn btn-outline btn-sm"
                  onClick={() => fillDemo('student1@examsphere.local', 'Student@123')}
                >
                  Student 1
                </button>
                <button
                  type="button"
                  className="btn btn-outline btn-sm"
                  onClick={() => fillDemo('student2@examsphere.local', 'Student@123')}
                >
                  Student 2
                </button>
              </>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
