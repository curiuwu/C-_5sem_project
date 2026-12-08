import { useEffect, useState, type ReactNode } from 'react';
import { Link, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { ApiError, api } from './api';
import { Account, Auth, BookingDetails } from './AccountPages';
import { BookingPage } from './BookingPages';
import { Catalog, Header, Home } from './PublicPages';
import { Admin, Moderation } from './StaffPages';
import type { User } from './types';

function Sheet({ children }: { children: ReactNode }) {
  return <main className="stage"><div className="sheet">{children}</div></main>;
}

function RequireUser({ user, loading, children }: { user?: User; loading: boolean; children: ReactNode }) {
  const location = useLocation();
  if (loading) return <Sheet><p role="status">Проверяем вход…</p></Sheet>;
  return user ? children : <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />;
}

export default function App() {
  const [user, setUser] = useState<User>();
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [loggingOut, setLoggingOut] = useState(false);
  useEffect(() => {
    let current = true;
    async function initialize() {
      try {
        const profile = await api.me().catch(reason => {
          if (reason instanceof ApiError && reason.status === 401) return undefined;
          throw reason;
        });
        if (current) setUser(profile);
      } catch (reason) {
        if (current) setError(reason instanceof Error ? reason.message : 'Сервис недоступен.');
      } finally {
        if (current) setLoading(false);
      }
    }
    void initialize();
    return () => { current = false; };
  }, []);

  async function logout() {
    if (loggingOut) return;
    setLoggingOut(true);
    setError('');
    try {
      await api.logout();
      window.location.replace('/');
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Не удалось выйти из аккаунта.');
    } finally {
      setLoggingOut(false);
    }
  }

  return <div className="app2">
    <Header user={user} onLogout={() => void logout()} />
    {error && <p className="v5-notice v5-global-notice" role="alert">{error}</p>}
    <Routes>
      <Route path="/" element={<Sheet><Home /></Sheet>} />
      <Route path="/spaces" element={<Sheet><Catalog /></Sheet>} />
      <Route path="/spaces/:id" element={<Sheet><BookingPage user={user} /></Sheet>} />
      <Route path="/spaces/:id/confirm" element={<RequireUser user={user} loading={loading}><Sheet><BookingPage user={user} confirmation /></Sheet></RequireUser>} />
      <Route path="/login" element={<Auth key="login" mode="login" onUser={setUser} />} />
      <Route path="/register" element={<Auth key="register" mode="register" onUser={setUser} />} />
      <Route path="/account" element={<RequireUser user={user} loading={loading}>{user && <Account user={user} onUser={setUser} />}</RequireUser>} />
      <Route path="/moderation" element={<RequireUser user={user} loading={loading}><Moderation user={user} /></RequireUser>} />
      <Route path="/admin" element={<RequireUser user={user} loading={loading}><Admin user={user} /></RequireUser>} />
      <Route path="/bookings/:id" element={<RequireUser user={user} loading={loading}><BookingDetails /></RequireUser>} />
      <Route path="/bookings/:id/cancel" element={<RequireUser user={user} loading={loading}><BookingDetails cancel /></RequireUser>} />
      <Route path="*" element={<Sheet><h1>Страница не найдена</h1><Link className="back" to="/">← На главную</Link></Sheet>} />
    </Routes>
  </div>;
}
