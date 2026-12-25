import { Link, NavLink } from 'react-router';

import { useSubmit } from '../hooks/useSubmit';
import type { Role } from '../api/types';
import { useSession } from '../session/session';
import { useTheme } from '../theme/theme';
import { Wordmark } from './Wordmark';

/** What each role finds in the navigation. */
const AREAS: Record<Role, { to: string; label: string }[]> = {
  Candidate: [{ to: '/attempts', label: 'My assessments' }],
  Recruiter: [
    { to: '/assessments', label: 'Assessments' },
    { to: '/questions', label: 'Questions' },
    { to: '/colleagues', label: 'Colleagues' },
  ],
  Admin: [
    { to: '/companies', label: 'Companies' },
    { to: '/languages', label: 'Languages' },
    { to: '/questions', label: 'Public library' },
  ],
};

/** The active page is marked by an underline as well as by colour. */
const linkClass = ({ isActive }: { isActive: boolean }) =>
  `border-b-2 py-1 ${isActive ? 'border-action text-ink' : 'border-transparent text-muted hover:text-ink'}`;

const buttonClass = 'rounded-panel border border-line px-3 py-1 text-sm hover:bg-raised';

/** Logo, navigation, who is signed in, and the theme switch. */
export function AppHeader() {
  const { state, api, restore } = useSession();
  const [theme, toggleTheme] = useTheme();
  const [signOut, runSignOut] = useSubmit();
  const account = state.status === 'signedIn' ? state.account : null;

  // Without an answer nobody knows whether the session still exists, so we ask again and show the truth.
  const leave = () => runSignOut(() => api.signOut().catch(restore));

  return (
    <header className="border-b border-line bg-surface print:hidden">
      <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-8 gap-y-2 px-4 py-3 sm:px-8">
        <Link to="/" aria-label="Caliber, start page">
          <Wordmark />
        </Link>
        {account && (
          <nav aria-label="Main" className="flex gap-6 text-sm">
            {AREAS[account.role].map(({ to, label }) => (
              <NavLink key={to} to={to} className={linkClass}>
                {label}
              </NavLink>
            ))}
          </nav>
        )}
        <div className="ml-auto flex flex-wrap items-center gap-3">
          {account && (
            <span className="text-sm">
              {account.fullName} <span className="text-muted">{account.email}</span>
            </span>
          )}
          {account && (
            <button type="button" className={buttonClass} disabled={signOut.isPending} onClick={() => void leave()}>
              Sign out
            </button>
          )}
          <button type="button" onClick={toggleTheme} className={buttonClass}>
            {/* The label names what the button does, not the current state. */}
            {theme === 'dark' ? 'Use light theme' : 'Use dark theme'}
          </button>
        </div>
      </div>
    </header>
  );
}
