import { createContext, useContext, useEffect, useState } from 'react';
import { authApi } from '../api/client';

const STORAGE_KEY = 'examsphere_auth';
const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [auth, setAuth] = useState(() => {
    try {
      const saved = localStorage.getItem(STORAGE_KEY);
      return saved ? JSON.parse(saved) : { token: null, user: null };
    } catch {
      return { token: null, user: null };
    }
  });
  const [loading, setLoading] = useState(Boolean(auth.token));

  useEffect(() => {
    if (!auth.token) {
      setLoading(false);
      return;
    }

    let cancelled = false;
    authApi
      .me(auth.token)
      .then((user) => {
        if (!cancelled) {
          const next = { token: auth.token, user };
          setAuth(next);
          localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
        }
      })
      .catch(() => {
        if (!cancelled) {
          localStorage.removeItem(STORAGE_KEY);
          setAuth({ token: null, user: null });
        }
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    function handleUnauthorized() {
      localStorage.removeItem(STORAGE_KEY);
      setAuth({ token: null, user: null });
    }

    window.addEventListener('examsphere:unauthorized', handleUnauthorized);
    return () => window.removeEventListener('examsphere:unauthorized', handleUnauthorized);
  }, []);

  async function login(email, password, portal) {
    const data = await authApi.login(email, password);
    const role = data.user.role;

    if (portal === 'staff' && role === 'Student') {
      throw new Error('Student accounts must sign in through the Applicant / Student Portal.');
    }
    if (portal === 'student' && role !== 'Student') {
      throw new Error('Administrator and Examiner accounts must sign in through the Staff Portal.');
    }

    const next = { token: data.token, user: data.user };
    localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
    setAuth(next);
    return data.user;
  }

  function logout() {
    localStorage.removeItem(STORAGE_KEY);
    setAuth({ token: null, user: null });
  }

  return (
    <AuthContext.Provider value={{ token: auth.token, user: auth.user, loading, login, logout }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
