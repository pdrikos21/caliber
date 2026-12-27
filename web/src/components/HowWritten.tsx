import { useCallback, useState } from 'react';

import type { AttemptResult, QuestionResult, RecordedEvents, RecordedWriting } from '../api/types';
import { gapOf, readable } from '../domain/recording';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { Disclosure } from './Disclosure';
import { HintsLater } from './HintsLater';
import { LoadedContent } from './LoadedContent';
import { WritingPlayer } from './WritingPlayer';

interface Props {
  attemptId: string;
  result: AttemptResult;
  question: QuestionResult;
}

/** One line below the submissions that opens to play back the writing. */
export function HowWritten(props: Props) {
  const [isOpen, setOpen] = useState(false);
  return (
    <ul>
      <Disclosure
        id={`writing-${props.question.id}`}
        isOpen={isOpen}
        onToggle={() => setOpen(!isOpen)}
        summary={<span>How it was written</span>}
      >
        <Writing {...props} />
      </Disclosure>
    </ul>
  );
}

function Writing({ attemptId, result: { status, startedAt, knowsOfEvents }, question }: Props) {
  const { api } = useSession();
  const { id, submissions } = question;
  const load = useCallback(async () => {
    const [writing, events] = await Promise.all([
      api.send<RecordedWriting>('GET', `results/${attemptId}/questions/${id}/writing`),
      knowsOfEvents ? api.send<RecordedEvents>('GET', `results/${attemptId}/events`) : null,
    ]);
    return { writing: readable(writing), away: events?.away ?? [] };
  }, [api, attemptId, id, knowsOfEvents]);
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {({ writing: { state, pieces }, away }) => {
        if (state === 'HeldBack') {
          return <HintsLater isOver={status === 'Finished'} />;
        }
        const gap = gapOf(state, pieces.some(({ isBroken }) => isBroken));
        return (
          <>
            {gap && <p className="mt-3 text-limit">{gap}</p>}
            <WritingPlayer
              pieces={pieces}
              away={away}
              submitted={submissions.map(({ submittedAt }) => Date.parse(submittedAt) - Date.parse(startedAt!))}
            />
          </>
        );
      }}
    </LoadedContent>
  );
}
