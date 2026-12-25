import { useCallback, useState } from 'react';
import { Link } from 'react-router';

import type { Assessment, CandidateInvitation, Page } from '../api/types';
import { progressOf } from '../domain/assessments';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { CopyField } from './CopyField';
import { Field } from './Field';
import { LoadedContent } from './LoadedContent';
import { Problem } from './Notice';
import { PAGE_SIZE, Pager } from './Pager';
import { StatusLabel } from './StatusLabel';

/** A link that was created during this visit. */
interface NewLink {
  /** The invitation that it belongs to. */
  id: string;
  email: string;
  link: string;
}

/** Inviting candidates, and how far each of them is. */
export function Invitations({ assessment }: { assessment: Assessment }) {
  const { api } = useSession();
  const [page, setPage] = useState(1);
  /** Newest first. The server only keeps a fingerprint of the secret, so this is the only copy. */
  const [links, setLinks] = useState<NewLink[]>([]);
  const path = `assessments/${assessment.id}/invitations`;
  const load = useCallback(
    () => api.send<Page<CandidateInvitation>>('GET', `${path}?size=${PAGE_SIZE}&page=${page}`),
    [api, path, page],
  );
  const [invitations, reload] = useLoad(load);

  const keepLink = (link: NewLink) => {
    setLinks((earlier) => [link, ...earlier]);
    // The new invitation is the first one on the first page.
    setPage(1);
    reload();
  };
  const forgetLink = (id: string) => {
    setLinks((earlier) => earlier.filter((link) => link.id !== id));
    reload();
  };

  return (
    <section aria-label="Candidates" className="mt-12">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h2 className="text-lg font-semibold">Candidates</h2>
        <Button look="quiet" onClick={reload}>
          Refresh
        </Button>
      </div>
      {assessment.status === 'Published' && <InviteForm path={path} onInvited={keepLink} />}
      {links.length > 0 && <NewLinks links={links} />}
      <LoadedContent content={invitations} reload={reload}>
        {({ items, total }) =>
          total === 0 ? (
            <p className="mt-8">Nobody is invited yet.</p>
          ) : (
            <>
              <InvitationTable assessmentId={assessment.id} path={path} invitations={items} onWithdrawn={forgetLink} />
              <Pager page={page} total={total} noun="invitation" onPage={setPage} />
            </>
          )
        }
      </LoadedContent>
    </section>
  );
}

function InviteForm({ path, onInvited }: { path: string; onInvited: (link: NewLink) => void }) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [email, setEmail] = useState('');
  const [validDays, setValidDays] = useState('7');

  const invite = () =>
    run(async () => {
      const { invitation, token } = await api.send<{ invitation: CandidateInvitation; token: string }>('POST', path, {
        email,
        validDays: Number(validDays),
      });
      setEmail('');
      onInvited({ id: invitation.id, email: invitation.email, link: `${window.location.origin}/invitation#${token}` });
    });

  return (
    <>
      <form
        className="mt-4 grid max-w-3xl items-start gap-6 sm:grid-cols-[1fr_10rem]"
        onSubmit={(event) => {
          event.preventDefault();
          void invite();
        }}
      >
        <Field
          name="email"
          label="Email of the candidate"
          type="email"
          required
          maxLength={254}
          // The browser would offer the addresses of the recruiter.
          autoComplete="off"
          hint="Only an account with this address can use the link."
          value={email}
          problem={submission.fields['email']}
          onChange={(event) => setEmail(event.target.value)}
        />
        <Field
          name="validDays"
          label="Days to start"
          type="number"
          min={1}
          max={60}
          required
          hint="From 1 to 60."
          value={validDays}
          onChange={(event) => setValidDays(event.target.value)}
        />
        <div>
          <Button type="submit" disabled={submission.isPending}>
            Create link
          </Button>
        </div>
      </form>
      {submission.problem && (
        <div className="mt-4 max-w-[70ch]">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
    </>
  );
}

function NewLinks({ links }: { links: NewLink[] }) {
  return (
    <section aria-label="New links" className="mt-8 grid max-w-3xl gap-4 border-l-4 border-accepted bg-surface px-4 py-3">
      <p>
        Caliber does not send emails, so send each link yourself. It is shown only now. If it gets lost, withdraw the
        invitation and create a new one.
      </p>
      {links.map(({ id, email, link }) => (
        <CopyField key={id} label={`Link for ${email}`} value={link} />
      ))}
    </section>
  );
}

function InvitationTable({
  assessmentId,
  path,
  invitations,
  onWithdrawn,
}: {
  assessmentId: string;
  path: string;
  invitations: CandidateInvitation[];
  onWithdrawn: (id: string) => void;
}) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const withdraw = (id: string) =>
    run(async () => {
      await api.send('DELETE', `${path}/${id}`);
      onWithdrawn(id);
    });
  return (
    <>
      {submission.problem && (
        <div className="mt-8 max-w-[70ch]">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      {/* A narrow screen scrolls the table and not the whole page. */}
      <div className="mt-8 overflow-x-auto">
        <table className="w-full text-left">
          <thead className="text-sm text-muted">
            <tr className="border-b border-muted">
              <th className="px-3 py-2 font-normal">Candidate</th>
              <th className="px-3 py-2 font-normal">Progress</th>
              <th className="px-3 py-2 font-normal">Details</th>
              <th className="px-3 py-2 font-normal">Link</th>
            </tr>
          </thead>
          <tbody>
            {invitations.map((invitation) => {
              const { label, note } = progressOf(invitation);
              return (
                <tr key={invitation.id} className="border-b border-line">
                  <th scope="row" className="px-3 py-3 font-semibold">
                    {invitation.attemptId ? (
                      <Link
                        to={`/assessments/${assessmentId}/results/${invitation.attemptId}`}
                        className="underline underline-offset-4 hover:text-action"
                      >
                        {invitation.email}
                      </Link>
                    ) : (
                      invitation.email
                    )}
                  </th>
                  <td className="px-3 py-3">
                    <StatusLabel label={label} isActive={invitation.attemptStatus === 'Running'} />
                  </td>
                  <td className="px-3 py-3 text-sm text-muted">{note}</td>
                  <td className="px-3 py-3">
                    {invitation.status === 'Open' && (
                      <button
                        type="button"
                        aria-label={`Withdraw the invitation of ${invitation.email}`}
                        disabled={submission.isPending}
                        onClick={() => void withdraw(invitation.id)}
                        className="text-action underline underline-offset-4"
                      >
                        Withdraw
                      </button>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </>
  );
}
