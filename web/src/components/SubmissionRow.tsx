import type { Question, SubmissionSummary } from '../api/types';
import { formatTime } from '../domain/format';
import { outcomeOf } from '../domain/verdicts';
import type { Place } from '../hooks/useSubmissions';
import { Disclosure } from './Disclosure';
import { SubmissionResult } from './SubmissionResult';
import { VerdictMark } from './VerdictMark';

interface Props {
  submission: SubmissionSummary;
  place: Place;
  question: Question;
  isOpen: boolean;
  onToggle: () => void;
  /** Puts the text of this submission into the editor. */
  onReuse: (source: string) => void;
}

/** One submission in the list. It opens to show the tests. */
export function SubmissionRow({ submission, place, question, isOpen, onToggle, onReuse }: Props) {
  const { id, languageId, submittedAt, passedTests, judgedTests, hiddenTests } = submission;
  const language = question.languages.find((candidate) => candidate.id === languageId);
  const outcome = outcomeOf(submission);
  return (
    <Disclosure
      id={`submission-${id}`}
      isOpen={isOpen}
      onToggle={onToggle}
      summary={
        <>
          <span className="font-mono">{formatTime(submittedAt)}</span>
          <span className="min-w-24 text-muted">{language?.displayName}</span>
          {/* A screen reader hears the verdict when it arrives. */}
          <span role="status" className="flex flex-wrap items-center gap-x-6">
            {outcome ? <VerdictMark verdict={outcome} withName /> : <span>Waiting for the verdict.</span>}
            {judgedTests > 0 && (
              <span className="text-sm text-muted">
                {passedTests} of {judgedTests} {hiddenTests?.passed === null && 'visible '}tests passed
              </span>
            )}
          </span>
        </>
      }
    >
      {/* Before the verdict there is nothing to show. */}
      {outcome && (
        <SubmissionResult
          id={id}
          place={place}
          outcome={outcome}
          question={question}
          timeFactor={language?.timeMultiplier ?? 1}
          onReuse={onReuse}
        />
      )}
    </Disclosure>
  );
}
