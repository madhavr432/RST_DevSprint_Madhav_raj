import { NavLink, Outlet } from 'react-router-dom';
import {
  LayoutDashboard,
  Users,
  BookOpen,
  HelpCircle,
  ClipboardList,
  Activity,
  LogOut,
  ShieldCheck,
} from 'lucide-react';
import { useAuth } from '../../context/AuthContext';

export function StaffLayout() {
  const { user, logout } = useAuth();
  const isAdmin = user?.role === 'Administrator';

  return (
    <div className="staff-shell">
      <aside className="staff-sidebar">
        <div className="brand-row">
          <ShieldCheck size={22} color="#818cf8" />
          <span>ExamSphere Staff</span>
        </div>

        <nav className="nav-links">
          <NavLink to="/staff/dashboard" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            <LayoutDashboard size={17} /> Dashboard
          </NavLink>

          {isAdmin && (
            <NavLink to="/staff/users" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
              <Users size={17} /> Users
            </NavLink>
          )}

          <NavLink to="/staff/subjects" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            <BookOpen size={17} /> Subjects
          </NavLink>

          <NavLink to="/staff/questions" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            <HelpCircle size={17} /> Question Bank
          </NavLink>

          <NavLink to="/staff/examinations" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            <ClipboardList size={17} /> Examinations
          </NavLink>

          <NavLink to="/staff/monitoring" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            <Activity size={17} /> Results &amp; Monitoring
          </NavLink>
        </nav>

        <div className="sidebar-footer">
          <div>
            <strong>{user?.fullName}</strong>
            <div style={{ color: '#94a3b8', fontSize: '0.8rem' }}>{user?.role}</div>
          </div>
          <button type="button" className="btn btn-outline btn-sm" onClick={logout}>
            <LogOut size={14} /> Sign Out
          </button>
        </div>
      </aside>

      <main className="main-content">
        <Outlet />
      </main>
    </div>
  );
}
