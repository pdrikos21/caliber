import { useCallback, useState } from 'react';
import { Link } from 'react-router';

import type { AttemptStatus, Review } from '../api/types';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { DecisionPart } from './DecisionPart';
import { LoadedContent } from './LoadedContent';
import { OpinionsPart } from './OpinionsPart';
import { PrivateNote } from './PrivateNote';

interface Props {
  assessmentId: string;
  attemptId: string;
  status: AttemptStatus;
}

/** What people think of a candidate, the decision, and the own private note. It loads on its own, because the points do not need it. */
export function PeopleSection({ assessmentId, attemptId, status }: Props) {
  const { api } = useSession();
  const load = useCallback(() => api.send<Review>('GET', `results/${attemptId}/review`), [api, attemptId]);
  const [content, reload] = useLoad(load);
  return (
    <section aria-label="Opinions and decision">
      <h2 className="border-b border-muted pb-2 text-lg font-semibold">Opinions and decision</h2>
      <LoadedContent content={content} reload={reload}>
        {(first) => <Opened assessmentId={assessmentId} attemptId={attemptId} status={status} first={first} reload={reload} />}
      </LoadedContent>
    </section>
  );
}

function Opened({ assessmentId, attemptId, status, first, reload }: Props & { first: Review; reload: () => void }) {
  /** Every change answers with the whole review, so nothing has to be loaded again. */
  const [review, setReview] = useState(first);
  const isOver = status === 'Finished' || status === 'Missed';
  const shared = { attemptId, review, onChange: setReview, onReload: reload };
  return (
    <>
      {!isOver && (
        <p className="mt-4 max-w-[70ch] text-muted">
          Grades and a decision are possible when the candidate has finished. Until then you can write a private note.
        </p>
      )}
      {status === 'Finished' &&
        (review.criteria.length > 0 ? (
          <OpinionsPart {...shared} />
        ) : (
          <p className="mt-4 max-w-[70ch] text-muted">
            This assessment has no criteria, so nobody gives grades. You can add some on{' '}
            <Link to={`/assessments/${assessmentId}`} className="text-action underline underline-offset-4">
              its page
            </Link>
            .
          </p>
        ))}
      {isOver && <DecisionPart {...shared} />}
      <PrivateNote attemptId={attemptId} first={review.note ?? ''} />
    </>
  );
}
