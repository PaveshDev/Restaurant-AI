import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuthStore } from '@/store/authStore';
import { homeFor, workspaces } from './workspaces';

export function ProtectedRoute() {
  const { user, accessToken } = useAuthStore();
  const { pathname } = useLocation();
  if (!accessToken || !user) return <Navigate to="/login" replace />;
  if (!workspaces[user.role]?.paths.includes(pathname.replace(/\/+$/, ''))) {
    return <Navigate to={homeFor(user.role)} replace />;
  }
  return <Outlet />;
}
