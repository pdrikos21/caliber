import { Navigate } from 'react-router';

import type { Role } from '../api/types';
import { SessionPending } from '../components/SessionPending';
import { useSession } from '../session/session';

/** The first page of each role. */
export const HOME: Record<Role, string> = {
  Candidate: '/attempts',
  Recruiter: '/assessments',
  Admin: '/companies',
};

/** The address "/" shows nothing itself. It leads everybody to the right first page. */
export function HomePage() {
  const { state } = useSession();
  switch (state.status) {
    case 'signedIn':
      return <Navigate to={HOME[state.account.role]} replace />;
    case 'signedOut':
      return <Navigate to="/login" replace />;
    default:
      return <SessionPending status={state.status} />;
  }
}
