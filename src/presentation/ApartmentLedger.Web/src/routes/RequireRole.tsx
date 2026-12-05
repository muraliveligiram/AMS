import type { ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { Loader } from '@/components/ui';
import { homePathFor, useAuth } from '@/hooks/useAuth';
import type { Role } from '@/types';

/** Route guard: requires a signed-in user with one of the given roles (UI only – the API enforces access too). */
export function RequireRole({ role, children }: { role: Role | Role[]; children: ReactNode }) {
  const { status, user } = useAuth();
  const location = useLocation();

  if (status === 'loading') return <Loader fullPage label="Restoring your session…" />;
  if (status === 'anonymous' || !user)
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />;
  if (!(Array.isArray(role) ? role : [role]).includes(user.role)) return <Navigate to={homePathFor(user)} replace />;
  return <>{children}</>;
}

export function HomeRedirect() {
  const { status, user } = useAuth();
  if (status === 'loading') return <Loader fullPage label="Restoring your session…" />;
  return <Navigate to={homePathFor(user)} replace />;
}
