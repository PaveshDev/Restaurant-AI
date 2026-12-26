import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import type { AuthenticatedUser } from '@/types';

const roles: Record<number, AuthenticatedUser['role']> = {
  1: 'SuperAdmin', 2: 'RestaurantOwner', 3: 'RestaurantManager', 4: 'RestaurantStaff', 5: 'Customer', 6: 'Kitchen', 7: 'Cashier',
};

function normaliseUser(user: AuthenticatedUser) {
  return { ...user, role: roles[Number(user.role)] ?? user.role };
}

interface AuthState {
  accessToken: string | null;
  refreshToken: string | null;
  user: AuthenticatedUser | null;
  setSession: (accessToken: string, refreshToken: string, user: AuthenticatedUser) => void;
  clearSession: () => void;
}

export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      accessToken: null,
      refreshToken: null,
      user: null,
      setSession: (accessToken, refreshToken, user) =>
        set({ accessToken, refreshToken, user: normaliseUser(user) }),
      clearSession: () =>
        set({ accessToken: null, refreshToken: null, user: null }),
    }),
    {
      name: 'restaurantai-auth',
      merge: (saved, current) => {
        const session = saved as Partial<AuthState> | undefined;
        return { ...current, ...session, user: session?.user ? normaliseUser(session.user) : null };
      },
    },
  ),
);
