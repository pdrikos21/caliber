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
  /** True when something about this candidate is held back until the own scorecard is there. */
  hidesHints: boolean;
  /** Called when the own scorecard, or giving no grades, opens the hints. */
  onJudged: () => void;
}

/** What people think of a candidate, the decision, and the own private note. It loads on its own, because the points do not need it. */
export function PeopleSection(props: Props) {
  const { attemptId } = props;
  const { api } = useSession();
  const load = useCallback(() => api.send<Review>('GET', `results/${attemptId}/review`), [api, attemptId]);
  const [content, reload] = useLoad(load);
  return (
    <section aria-label="Opinions and decision">
      <h2 className="border-b border-muted pb-2 text-lg font-semibold">Opinions and decision</h2>
      <LoadedContent content={content} reload={reload}>
        {(first) => <Opened {...props} first={first} reload={reload} />}
      </LoadedContent>
    </section>
  );
}

interface OpenedProps extends Props {
  first: Review;
  reload: () => void;
}

function Opened({ assessmentId, attemptId, status, hidesHints, onJudged, first, reload }: OpenedProps) {
  /** Every change answers with the whole review, so nothing has to be loaded again. */
  const [review, setReview] = useState(first);
  const isOver = status === 'Finished' || status === 'Missed';
  const change = (next: Review) => {
    setReview(next);
    if (!review.own && next.own) {
      onJudged();
    }
  };
  const shared = { attemptId, review, onChange: change, onReload: reload };
  return (
    <>
      {!isOver && (
        <p className="mt-4 max-w-[70ch] text-muted">
          Grades and a decision are possible when the candidate has finished. Until then you can write a private note.
        </p>
      )}
      {status === 'Finished' &&
        (review.criteria.length > 0 ? (
          <OpinionsPart {...shared} hidesHints={hidesHints} />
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
