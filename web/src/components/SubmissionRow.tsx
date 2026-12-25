import type { Question, SubmissionSummary } from '../api/types';
import { formatTime } from '../domain/format';
import { outcomeOf } from '../domain/verdicts';
import { SubmissionResult } from './SubmissionResult';
import { VerdictMark } from './VerdictMark';

interface Props {
  submission: SubmissionSummary;
  question: Question;
  isOpen: boolean;
  onToggle: () => void;
  /** Puts the text of this submission into the editor. */
  onReuse: (source: string) => void;
}

/** One submission in the list. It opens to show the tests. */
export function SubmissionRow({ submission, question, isOpen, onToggle, onReuse }: Props) {
  const { id, languageId, submittedAt, passedTests, judgedTests } = submission;
  const language = question.languages.find((candidate) => candidate.id === languageId);
  const outcome = outcomeOf(submission);
  const detailsId = `submission-${id}`;
  return (
    <li className={`border-b border-line ${isOpen ? 'bg-surface' : ''}`}>
      <button
        type="button"
        aria-expanded={isOpen}
        aria-controls={detailsId}
        onClick={onToggle}
        className="flex w-full flex-wrap items-center gap-x-6 gap-y-1 px-3 py-3 text-left hover:bg-raised"
      >
        <span className="font-mono">{formatTime(submittedAt)}</span>
        <span className="min-w-24 text-muted">{language?.displayName}</span>
        {/* A screen reader hears the verdict when it arrives. */}
        <span role="status" className="flex flex-wrap items-center gap-x-6">
          {outcome ? (
            <VerdictMark verdict={outcome} withName />
          ) : (
            <span>Waiting for the verdict.</span>
          )}
          {judgedTests > 0 && (
            <span className="text-sm text-muted">
              {passedTests} of {judgedTests} tests passed
            </span>
          )}
        </span>
      </button>
      <div id={detailsId} hidden={!isOpen} className="px-3 pb-6">
        {/* Only what is open and judged is loaded. */}
        {isOpen && outcome && (
          <SubmissionResult id={id} outcome={outcome} question={question} timeFactor={language?.timeMultiplier ?? 1} onReuse={onReuse} />
        )}
      </div>
    </li>
  );
}
