import { Navigate, Outlet, useLocation } from 'react-router';

import type { Role } from '../api/types';
import { SessionPending } from '../components/SessionPending';
import { returnTo, useSession } from './session';

/**
 * Shows the pages of one role only to that role. This is for orientation and not for security:
 * the api checks every request itself, whatever the browser shows.
 */
export function RequireRole({ only }: { only: Role }) {
  const { state } = useSession();
  const location = useLocation();
  if (state.status === 'signedOut') {
    return <Navigate to="/login" replace state={returnTo(location)} />;
  }
  if (state.status !== 'signedIn') {
    return <SessionPending status={state.status} />;
  }
  return state.account.role === only ? <Outlet /> : <Navigate to="/" replace />;
}
