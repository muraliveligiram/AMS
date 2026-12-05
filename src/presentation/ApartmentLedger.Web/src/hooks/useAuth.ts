import { createContext, useContext } from 'react';
import type { AuthUser, LoginCredentials, Role } from '@/types';

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous';

export interface AuthContextValue {
  status: AuthStatus;
  user: AuthUser | null;
  login: (credentials: LoginCredentials) => Promise<AuthUser>;
  logout: () => Promise<void>;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside <AuthProvider>');
  return ctx;
}

/** Admins and apartment admins share the management area; apartment admins see only their apartments. */
export const canManage = (user: AuthUser | null) => user?.role === 'Admin' || user?.role === 'ApartmentAdmin';

/** Full admin: every apartment, users and categories. */
export const isFullAdmin = (user: AuthUser | null) => user?.role === 'Admin';

export const roleLabel = (role: Role) =>
  role === 'Admin' ? 'Building admin' : role === 'ApartmentAdmin' ? 'Apartment admin' : 'Flat owner';

export const homePathFor = (user: AuthUser | null) =>
  canManage(user) ? '/admin/dashboard' : user?.role === 'FlatOwner' ? '/owner/dashboard' : '/login';
