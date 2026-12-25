import { Link, Navigate, useLocation } from 'react-router';

import { EntryForm } from '../components/EntryForm';
import { EntryLayout } from '../components/EntryLayout';
import { Field } from '../components/Field';
import { NewPasswordField } from '../components/NewPasswordField';
import { PageHeading } from '../components/PageHeading';
import { useSubmit } from '../hooks/useSubmit';
import { returnAddress, useSession } from '../session/session';

/** Creates a candidate. Recruiters get a link from their company instead. */
export function RegisterPage() {
  const { state, api } = useSession();
  const location = useLocation();
  const [submission, run] = useSubmit();

  if (state.status === 'signedIn') {
    return <Navigate to={returnAddress(location)} replace />;
  }
  return (
    <EntryLayout>
      <PageHeading title="Create an account">
        For candidates. Use the email address that your invitation was sent to.
      </PageHeading>
      <EntryForm
        submission={submission}
        action="Create account"
        onSubmit={(values) => void run(() => api.enter('auth/register', values))}
      >
        <Field
          name="fullName"
          label="Full name"
          hint="Recruiters see this name."
          problem={submission.fields['fullName']}
          autoComplete="name"
          maxLength={100}
          required
        />
        <Field
          name="email"
          label="Email"
          type="email"
          problem={submission.fields['email']}
          autoComplete="username"
          required
        />
        <NewPasswordField problem={submission.fields['password']} />
      </EntryForm>
      <p className="mt-8 text-muted">
        Already have an account?{' '}
        <Link to="/login" state={location.state} className="text-action underline underline-offset-4">
          Sign in
        </Link>
      </p>
    </EntryLayout>
  );
}
