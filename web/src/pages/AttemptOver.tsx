import { useEffect } from 'react';

import type { Attempt } from '../api/types';
import { ButtonLink } from '../components/Button';
import { ComparedToOthers } from '../components/ComparedToOthers';
import { HandedIn } from '../components/HandedIn';
import { PageHeading } from '../components/PageHeading';
import { forgetDrafts } from '../domain/drafts';
import { formatDay, formatMoment } from '../domain/format';

/** After the end. It says what happened and that nothing is left to do. */
export function AttemptOver({ attempt }: { attempt: Attempt }) {
  useEffect(() => forgetDrafts(attempt.id), [attempt.id]);
  return (
    <>
      <PageHeading title={attempt.title}>{describe(attempt)}</PageHeading>
      {/* The company can delete it earlier, but not later. */}
      {attempt.deletesAt && <p className="mt-3 text-muted">Everything about this attempt is deleted by {formatDay(attempt.deletesAt)}.</p>}
      {attempt.status === 'Finished' && (
        <>
          <HandedIn attemptId={attempt.id} />
          <ComparedToOthers attemptId={attempt.id} />
        </>
      )}
      <div className="mt-8">
        <ButtonLink look="quiet" to="/attempts">
          Back to my assessments
        </ButtonLink>
      </div>
    </>
  );
}

function describe({ status, organizationName, startBefore, deadline, finishedAt }: Attempt): string {
  if (status === 'Missed') {
    return `This assessment had to start before ${formatMoment(startBefore)}. Ask ${organizationName} for a new invitation.`;
  }
  const end = finishedAt
    ? `You handed in on ${formatMoment(finishedAt)}.`
    : `Your time was over on ${formatMoment(deadline!)}.`;
  return `${end} Everything that you had submitted until then counts, and ${organizationName} can see it.`;
}
