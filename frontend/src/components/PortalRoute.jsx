import { Navigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

export function PortalRoute({ allowedRoles, redirectTo, children }) {
  const { user, loading } = useAuth();

  if (loading) {
    return <div className="main-content">Loading session...</div>;
  }

  if (!user) {
    return <Navigate to={redirectTo} replace />;
  }

  if (!allowedRoles.includes(user.role)) {
    return <Navigate to={user.role === 'Student' ? '/student/exams' : '/staff/dashboard'} replace />;
  }

  return children;
}
