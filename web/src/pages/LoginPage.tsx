import { Link, Navigate, useLocation } from 'react-router';

import { EntryForm } from '../components/EntryForm';
import { EntryLayout } from '../components/EntryLayout';
import { Field } from '../components/Field';
import { PageHeading } from '../components/PageHeading';
import { useSubmit } from '../hooks/useSubmit';
import { returnAddress, useSession } from '../session/session';

/** Signs in people of every role. The account decides what they see afterwards. */
export function LoginPage() {
  const { state, api } = useSession();
  const location = useLocation();
  const [submission, run] = useSubmit();

  if (state.status === 'signedIn') {
    return <Navigate to={returnAddress(location)} replace />;
  }
  return (
    <EntryLayout>
      <PageHeading title="Sign in" />
      <EntryForm
        submission={submission}
        action="Sign in"
        onSubmit={(values) => void run(() => api.enter('auth/login', values))}
      >
        <Field name="email" label="Email" type="email" autoComplete="username" required />
        <Field name="password" label="Password" type="password" autoComplete="current-password" required />
      </EntryForm>
      <p className="mt-8 text-muted">
        New here?{' '}
        {/* The state goes along, so an invitation is not lost on the way. */}
        <Link to="/register" state={location.state} className="text-action underline underline-offset-4">
          Create a candidate account
        </Link>
      </p>
    </EntryLayout>
  );
}
