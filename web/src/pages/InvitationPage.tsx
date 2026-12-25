import { useLocation, useNavigate } from 'react-router';

import type { Account, Attempt } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { SessionPending } from '../components/SessionPending';
import { useSubmit } from '../hooks/useSubmit';
import { returnTo, useSession } from '../session/session';
import { BrokenLink } from './BrokenLink';

/**
 * A candidate follows the link of a company: /invitation#secret. The part after # never leaves
 * the browser by itself, so the secret is in no log file. It stays in the address until the
 * person has signed in or registered.
 */
export function InvitationPage() {
  const { state } = useSession();
  const location = useLocation();
  const token = location.hash.slice(1);
  if (!token) {
    return <BrokenLink />;
  }
  switch (state.status) {
    case 'signedIn':
      return <Accept account={state.account} token={token} />;
    case 'signedOut':
      return (
        <>
          <PageHeading title="You are invited to an assessment">
            Sign in or create an account to accept. Use the email address that the invitation was sent to, because it
            works only for that one.
          </PageHeading>
          <div className="mt-8 flex flex-wrap gap-4">
            <ButtonLink to="/register" state={returnTo(location)}>
              Create an account
            </ButtonLink>
            <ButtonLink look="quiet" to="/login" state={returnTo(location)}>
              Sign in
            </ButtonLink>
          </div>
        </>
      );
    default:
      return <SessionPending status={state.status} />;
  }
}

/** The last step. Accepting is a click of its own, because it cannot be undone. */
function Accept({ account, token }: { account: Account; token: string }) {
  const { api } = useSession();
  const navigate = useNavigate();
  const [submission, run] = useSubmit();
  const [signOut, runSignOut] = useSubmit();
  const isCandidate = account.role === 'Candidate';
  // Trying again with the same account cannot work, so the page offers only the way out.
  const isWrongAccount = !isCandidate || submission.code === 'invitation.other_email';

  const accept = () =>
    run(async () => {
      const attempt = await api.send<Attempt>('POST', 'invitations/accept', { token });
      // Replacing the address also removes the secret from the history of the browser.
      await navigate('/attempts', { replace: true, state: { accepted: attempt.title } });
    });

  return (
    <>
      <PageHeading title="You are invited to an assessment">
        You are signed in as {account.fullName} ({account.email}).{' '}
        {isCandidate
          ? 'Accepting does not start the clock. You choose later when to begin.'
          : 'Only a candidate account can accept an invitation.'}
      </PageHeading>
      {submission.problem && (
        <div className="mt-6 max-w-[65ch]">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-8">
        {isWrongAccount ? (
          <Button disabled={signOut.isPending} onClick={() => void runSignOut(() => api.signOut())}>
            Use another account
          </Button>
        ) : (
          <Button disabled={submission.isPending} onClick={() => void accept()}>
            Accept invitation
          </Button>
        )}
      </div>
    </>
  );
}
