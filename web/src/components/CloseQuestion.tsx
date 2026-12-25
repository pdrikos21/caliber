import { useSubmit } from '../hooks/useSubmit';
import { Button } from './Button';
import { Problem } from './Notice';

interface Props {
  isLast: boolean;
  /** True when the page holds something that the server does not have. */
  isUnsaved: boolean;
  isProgram: boolean;
  onClose: () => Promise<void>;
}

/**
 * The end of a question that has a time of its own. There is no way back, so the button itself
 * says what gets lost.
 */
export function CloseQuestion({ isLast, isUnsaved, isProgram, onClose }: Props) {
  const [submission, run] = useSubmit();
  const step = isLast ? 'Hand in' : 'Go to the next question';
  const lost = isProgram ? 'without submitting my latest version' : 'without saving my choice';
  return (
    <section aria-label="Leave this question" className="mt-12 max-w-[70ch] border-t border-line pt-6">
      <p className={isUnsaved ? 'text-limit' : 'text-muted'}>
        {isUnsaved &&
          (isProgram ? 'Your latest version is not submitted, so it does not count. ' : 'Your choice is not saved. ')}
        {isLast
          ? 'This is the last question. After it, you cannot change anything.'
          : 'You cannot come back to this question. The next one opens at once, and its time starts.'}
      </p>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-4">
        <Button look="quiet" disabled={submission.isPending} onClick={() => void run(onClose)}>
          {isUnsaved ? `${step} ${lost}` : step}
        </Button>
      </div>
    </section>
  );
}
