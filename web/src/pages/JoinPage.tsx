import { useState } from 'react';
import { Navigate, useLocation } from 'react-router';

import { Button } from '../components/Button';
import { EntryForm } from '../components/EntryForm';
import { EntryLayout } from '../components/EntryLayout';
import { Field } from '../components/Field';
import { NewPasswordField } from '../components/NewPasswordField';
import { PageHeading } from '../components/PageHeading';
import { SessionPending } from '../components/SessionPending';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { BrokenLink } from './BrokenLink';

/**
 * A new recruiter follows the link of a colleague: /join#secret. The part after # never leaves
 * the browser by itself, so the secret is in no log file.
 */
export function JoinPage() {
  const { state, api } = useSession();
  const { hash } = useLocation();
  const [submission, run] = useSubmit();
  const [signOut, runSignOut] = useSubmit();
  // Joining also signs in. This page must then not complain that somebody is signed in.
  const [hasJoined, setJoined] = useState(false);

  const token = hash.slice(1);
  if (!token) {
    return <BrokenLink />;
  }
  if (state.status === 'loading' || state.status === 'unreachable') {
    return <SessionPending status={state.status} />;
  }
  if (state.status === 'signedIn') {
    return hasJoined ? (
      <Navigate to="/" replace />
    ) : (
      <>
        <PageHeading title="You are already signed in">
          This link creates a new recruiter account. You are signed in as {state.account.fullName} (
          {state.account.email}). Sign out first to use it.
        </PageHeading>
        <div className="mt-6">
          <Button disabled={signOut.isPending} onClick={() => void runSignOut(() => api.signOut())}>
            Sign out
          </Button>
        </div>
      </>
    );
  }
  const join = (values: Record<string, string>) =>
    run(async () => {
      await api.enter('recruiter-invitations/accept', { ...values, token });
      setJoined(true);
    });
  return (
    <EntryLayout>
      <PageHeading title="Join your company">
        Your account uses the email address that this invitation was sent to.
      </PageHeading>
      <EntryForm submission={submission} action="Create account" onSubmit={(values) => void join(values)}>
        <Field
          name="fullName"
          label="Full name"
          problem={submission.fields['fullName']}
          autoComplete="name"
          maxLength={100}
          required
        />
        <NewPasswordField problem={submission.fields['password']} />
      </EntryForm>
    </EntryLayout>
  );
}
