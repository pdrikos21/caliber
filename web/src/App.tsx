import { NavLink, Route, Routes } from 'react-router';

import { Wordmark } from './components/Wordmark';
import { NotFoundPage } from './pages/NotFoundPage';
import { TrialPage } from './pages/TrialPage';
import { VerdictsPage } from './pages/VerdictsPage';
import { useTheme } from './theme/theme';

/** The active page is marked by an underline as well as by colour. */
const linkClass = ({ isActive }: { isActive: boolean }) =>
  `border-b-2 py-1 ${isActive ? 'border-action text-ink' : 'border-transparent text-muted hover:text-ink'}`;

/** The frame around every page: logo, navigation, theme switch, content. */
export function App() {
  const [theme, toggleTheme] = useTheme();
  return (
    <>
      {/* Lets keyboard users jump over the navigation. */}
      <a
        href="#content"
        className="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:bg-surface focus:p-2"
      >
        Skip to content
      </a>
      <header className="border-b border-line bg-surface print:hidden">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-8 gap-y-2 px-4 py-3 sm:px-8">
          <Wordmark />
          <nav aria-label="Main" className="flex gap-6 text-sm">
            <NavLink to="/" end className={linkClass}>
              Runner trial
            </NavLink>
            <NavLink to="/verdicts" className={linkClass}>
              Verdicts
            </NavLink>
          </nav>
          <button
            type="button"
            onClick={toggleTheme}
            className="ml-auto rounded-panel border border-line px-3 py-1 text-sm hover:bg-raised"
          >
            {/* The label names what the button does, not the current state. */}
            {theme === 'dark' ? 'Use light theme' : 'Use dark theme'}
          </button>
        </div>
      </header>
      <main id="content" className="mx-auto max-w-6xl px-4 py-10 sm:px-8">
        <Routes>
          <Route path="/" element={<TrialPage />} />
          <Route path="/verdicts" element={<VerdictsPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Routes>
      </main>
    </>
  );
}
