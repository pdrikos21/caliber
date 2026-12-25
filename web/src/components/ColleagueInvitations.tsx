import { useCallback, useState } from 'react';

import type { ColleagueInvitation } from '../api/types';
import { formatMoment } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { Field } from './Field';
import { LoadedContent } from './LoadedContent';
import { NewLinks, type NewLink } from './NewLinks';
import { Problem } from './Notice';

const PATH = 'recruiter-invitations';

interface Props {
  /** Only for an Admin. A recruiter always invites to the own company, and the api makes sure of that. */
  companyId?: string;
  /** False while the company is suspended, because nobody could use a new link. */
  canInvite: boolean;
}

/** Inviting recruiters to a company, and the links that still work. */
export function ColleagueInvitations({ companyId, canInvite }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [withdrawal, runWithdrawal] = useSubmit();
  const [email, setEmail] = useState('');
  /** Newest first. */
  const [links, setLinks] = useState<NewLink[]>([]);
  const query = companyId ? `?organizationId=${companyId}` : '';
  const load = useCallback(() => api.send<ColleagueInvitation[]>('GET', PATH + query), [api, query]);
  const [invitations, reload] = useLoad(load);

  const invite = () =>
    run(async () => {
      const { invitation, token } = await api.send<{ invitation: ColleagueInvitation; token: string }>('POST', PATH, {
        email,
        ...(companyId && { organizationId: companyId }),
      });
      setEmail('');
      const link = `${window.location.origin}/join#${token}`;
      setLinks((earlier) => [{ id: invitation.id, email: invitation.email, link }, ...earlier]);
      reload();
    });
  const withdraw = (id: string) =>
    runWithdrawal(async () => {
      await api.send('DELETE', `${PATH}/${id}${query}`);
      setLinks((earlier) => earlier.filter((link) => link.id !== id));
      reload();
    });

  return (
    <section aria-label="Invitations" className="mt-10">
      <h2 className="text-lg font-semibold">Invite a recruiter</h2>
      {canInvite ? (
        <form
          className="mt-4 grid max-w-xl gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            void invite();
          }}
        >
          <Field
            name="email"
            label="Email of the recruiter"
            type="email"
            required
            maxLength={254}
            // The browser would offer the own address.
            autoComplete="off"
            hint="The new account gets this address. The link works once and for seven days."
            value={email}
            problem={submission.fields['email']}
            onChange={(event) => setEmail(event.target.value)}
          />
          {submission.problem && <Problem>{submission.problem}</Problem>}
          <div>
            <Button type="submit" disabled={submission.isPending}>
              Create link
            </Button>
          </div>
        </form>
      ) : (
        <p className="mt-4">Nobody can join while the company is suspended.</p>
      )}
      {links.length > 0 && <NewLinks links={links} />}

      <h2 className="mt-12 text-lg font-semibold">Open invitations</h2>
      {withdrawal.problem && (
        <div className="mt-4 max-w-[70ch]">
          <Problem>{withdrawal.problem}</Problem>
        </div>
      )}
      <LoadedContent content={invitations} reload={reload}>
        {(open) =>
          open.length === 0 ? (
            <p className="mt-4">Nobody has an open link.</p>
          ) : (
            <ul className="mt-4 max-w-3xl border-t border-line">
              {open.map(({ id, email: invited, expiresAt }) => (
                <li key={id} className="flex flex-wrap items-baseline gap-x-6 gap-y-1 border-b border-line py-3">
                  {/* An address can be longer than a phone is wide. */}
                  <span className="min-w-0 font-semibold break-all">{invited}</span>
                  <span className="text-sm text-muted">The link works until {formatMoment(expiresAt)}.</span>
                  <button
                    type="button"
                    aria-label={`Withdraw the invitation of ${invited}`}
                    disabled={withdrawal.isPending}
                    onClick={() => void withdraw(id)}
                    className="ml-auto text-action underline underline-offset-4"
                  >
                    Withdraw
                  </button>
                </li>
              ))}
            </ul>
          )
        }
      </LoadedContent>
    </section>
  );
}
