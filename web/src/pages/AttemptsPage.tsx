import { useCallback } from 'react';
import { useLocation } from 'react-router';

import type { Attempt } from '../api/types';
import { ButtonLink } from '../components/Button';
import { ComparedToOthers } from '../components/ComparedToOthers';
import { LoadedContent } from '../components/LoadedContent';
import { Success } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { StatusLabel } from '../components/StatusLabel';
import { count, formatMoment } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** The first page of a candidate: every assessment that this person was invited to. */
export function AttemptsPage() {
  const { api } = useSession();
  const { state } = useLocation();
  const load = useCallback(() => api.send<Attempt[]>('GET', 'attempts'), [api]);
  const [attempts, reload] = useLoad(load);
  const accepted = (state as { accepted?: string } | null)?.accepted;

  return (
    <>
      <PageHeading title="My assessments" />
      {accepted && (
        <div className="mt-6">
          <Success>You accepted the invitation to &ldquo;{accepted}&rdquo;.</Success>
        </div>
      )}
      <LoadedContent content={attempts} reload={reload}>
        {(items) =>
          items.length === 0 ? (
            <p className="mt-8 max-w-[65ch]">
              There is nothing here yet. Open the link that a company sent you, and its assessment appears on this page.
            </p>
          ) : (
            <ul className="mt-8 border-t border-line">
              {items.map((attempt) => (
                <AttemptRow key={attempt.id} attempt={attempt} />
              ))}
            </ul>
          )
        }
      </LoadedContent>
    </>
  );
}

function AttemptRow({ attempt }: { attempt: Attempt }) {
  const { label, note } = describe(attempt);
  const isRunning = attempt.status === 'Running';
  return (
    <li className="grid gap-x-8 gap-y-1 border-b border-line px-3 py-4 md:grid-cols-[1fr_20rem]">
      <div>
        <h2 className="text-lg font-semibold">{attempt.title}</h2>
        <p className="text-muted">{attempt.organizationName}</p>
        <p className="mt-2 font-mono text-sm">
          {count(attempt.durationMinutes, 'minute')}, {count(attempt.questionCount, 'question')},{' '}
          {count(attempt.totalPoints, 'point')}
        </p>
      </div>
      <div>
        <StatusLabel label={label} isActive={attempt.canStart || isRunning} />
        <p className="mt-1 text-sm text-muted">{note}</p>
        {attempt.status === 'Finished' && <ComparedToOthers attemptId={attempt.id} />}
        {(attempt.canStart || isRunning) && (
          <div className="mt-3">
            <ButtonLink to={`/attempts/${attempt.id}`} aria-label={`${isRunning ? 'Continue' : 'Open'} ${attempt.title}`}>
              {isRunning ? 'Continue' : 'Open'}
            </ButtonLink>
          </div>
        )}
      </div>
    </li>
  );
}

/** The state of an attempt in the words of its candidate. */
function describe({ status, canStart, startBefore, deadline }: Attempt): { label: string; note: string } {
  switch (status) {
    case 'Waiting':
      return canStart
        ? { label: 'Ready to start', note: `Start before ${formatMoment(startBefore)}.` }
        : { label: 'Closed', note: 'The company closed this assessment before you started.' };
    case 'Running':
      return { label: 'In progress', note: deadline ? `Your time ends on ${formatMoment(deadline)}.` : '' };
    case 'Finished':
      return { label: 'Finished', note: 'The company sees your answers.' };
    case 'Missed':
      return { label: 'Missed', note: `It had to start before ${formatMoment(startBefore)}.` };
  }
}
