import { NavLink, Outlet } from 'react-router-dom';
import { GraduationCap, LogOut } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';

export function StudentLayout() {
  const { user, logout } = useAuth();

  return (
    <div className="student-shell">
      <header className="student-topbar">
        <div style={{ display: 'flex', alignItems: 'center', gap: '0.6rem', fontWeight: 700, fontSize: '1.1rem' }}>
          <GraduationCap size={22} />
          <span>ExamSphere Applicant Portal</span>
        </div>

        <nav className="student-nav">
          <NavLink to="/student/exams" className={({ isActive }) => (isActive ? 'active' : '')}>
            Assigned Exams
          </NavLink>
          <NavLink to="/student/results" className={({ isActive }) => (isActive ? 'active' : '')}>
            My Results
          </NavLink>
        </nav>

        <div style={{ display: 'flex', alignItems: 'center', gap: '0.85rem', fontSize: '0.9rem' }}>
          <span style={{ fontWeight: 600 }}>{user?.fullName}</span>
          <button type="button" className="btn btn-sm btn-topbar-logout" onClick={logout}>
            <LogOut size={14} /> Sign Out
          </button>
        </div>
      </header>

      <main className="main-content">
        <Outlet />
      </main>
    </div>
  );
}
