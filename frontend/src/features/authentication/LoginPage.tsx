import { homeFor } from '@/routes/workspaces';
import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { authApi } from '@/api/authApi';
import { useAuthStore } from '@/store/authStore';

export function LoginPage() {
  const queries = useQueryClient();
  const navigate = useNavigate();
  const setSession = useAuthStore((s) => s.setSession);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const response = await authApi.login({ email, password });
      queries.clear();
      setSession(response.accessToken, response.refreshToken, response.user);
      navigate(homeFor(useAuthStore.getState().user?.role), { replace: true });
    } catch {
      setError('Invalid credentials. Please verify your email and password.');
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen flex items-center justify-center bg-[#f4f7f5] px-4 py-8">
      <div className="w-full max-w-md rounded-xl bg-white p-6 sm:p-9 shadow-sm border border-slate-200 space-y-6">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">Staff sign in</h1>
          <p className="text-sm text-slate-600 mt-1">
            Use the email and password for your restaurant account.
          </p>
        </div>

        {error && (
          <div role="alert" className="rounded-lg bg-red-50 border border-red-200 p-3 text-sm text-red-700">
            {error}
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label className="block text-sm font-medium text-slate-700" htmlFor="login-email">Email</label>
            <input
              type="email" id="login-email" autoComplete="username"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>
          <div>
            <label className="block text-sm font-medium text-slate-700" htmlFor="login-password">Password</label>
            <input
              type="password" id="login-password" autoComplete="current-password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>
          <button
            type="submit"
            disabled={loading}
            className="w-full rounded-lg bg-[#124c40] px-4 py-2.5 text-sm font-medium text-white hover:bg-[#103e35] disabled:opacity-50"
          >
            {loading ? 'Signing in...' : 'Sign In'}
          </button>
        </form>
        <Link className="block text-center text-sm underline" to="/reset">Forgot password?</Link>

        <p className="text-center text-sm text-slate-600">
          New restaurant?{' '}
          <Link to="/register" className="font-medium text-slate-900 underline">
            Create your workspace
          </Link>
        </p>
      </div>
    </div>
  );
}
