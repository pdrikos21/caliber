import { useCallback, useState } from 'react';

import type { AttemptResult, RecordedEvents } from '../api/types';
import { gapOf, happeningsOf, readable, summaryOf } from '../domain/recording';
import { formatClock } from '../domain/time';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { ActivityLegend, ActivityRuler } from './ActivityRuler';
import { Button } from './Button';
import { HintsLater } from './HintsLater';
import { LoadedContent } from './LoadedContent';

/** More than this many lines are only shown when somebody asks for them. */
const FIRST_LINES = 12;

interface Props {
  attemptId: string;
  result: AttemptResult;
}

/** When the candidate left the page and pasted something. It loads on its own, because the points do not need it. */
export function WhileWorking({ attemptId, result }: Props) {
  const { api } = useSession();
  const load = useCallback(
    async () => readable(await api.send<RecordedEvents>('GET', `results/${attemptId}/events`)),
    [api, attemptId],
  );
  const [content, reload] = useLoad(load);
  return (
    <section aria-label="While the candidate worked" className="mt-14">
      <h2 className="border-b border-muted pb-2 text-lg font-semibold">While the candidate worked</h2>
      <LoadedContent content={content} reload={reload}>
        {(events) =>
          events.state === 'HeldBack' ? (
            <HintsLater isOver={result.status === 'Finished'} />
          ) : (
            <>
              <Events events={events} result={result} />
              <p className="mt-6 max-w-[70ch] text-sm text-muted">
                The browser of the candidate noted this. It is a hint and no proof, and it never changes points. Many people
                write in their own editor and paste the result, and a page that is not in front can also be a notification or
                a second screen.
              </p>
            </>
          )
        }
      </LoadedContent>
    </section>
  );
}

function Events({ events, result: { startedAt, endsAt, questions } }: { events: RecordedEvents; result: AttemptResult }) {
  const [showsAll, setShowsAll] = useState(false);
  const happenings = happeningsOf(events);
  const shown = showsAll ? happenings : happenings.slice(0, FIRST_LINES);
  const start = Date.parse(startedAt!);
  const gap = gapOf(events.state);
  const pastes = events.pastes.filter(({ isOwn }) => !isOwn).map(({ at }) => at);
  const submitted = questions.flatMap(({ submissions }) => submissions.map(({ submittedAt }) => Date.parse(submittedAt) - start));
  const positionOf = (id: string) => questions.find((question) => question.id === id)?.position;
  return (
    <>
      {gap && <p className="mt-3 text-limit">{gap}</p>}
      <p className="mt-3">{summaryOf(events)}</p>
      <div className="mt-4 mb-2">
        <ActivityRuler from={0} to={Date.parse(endsAt!) - start} away={events.away} pastes={pastes} submitted={submitted} />
      </div>
      <ActivityLegend hasAway={events.away.length > 0} hasSubmitted={submitted.length > 0} />
      {shown.length > 0 && (
        <ol className="mt-4 max-w-[80ch] border-t border-line">
          {shown.map(({ at, text, questionId }, index) => (
            // Two things can happen at the same moment, and the list never changes its order.
            <li key={index} className="flex gap-x-6 border-b border-line py-1.5">
              <span className="min-w-14 text-right font-mono">{formatClock(at)}</span>
              <span>
                {text}
                {questionId && positionOf(questionId) && <span className="text-muted">, question {positionOf(questionId)}</span>}
              </span>
            </li>
          ))}
        </ol>
      )}
      {shown.length < happenings.length && (
        <div className="mt-4">
          <Button look="quiet" onClick={() => setShowsAll(true)}>
            Show all {happenings.length}
          </Button>
        </div>
      )}
    </>
  );
}
