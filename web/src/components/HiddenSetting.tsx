import type { Assessment, HiddenFeedback } from '../api/types';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Problem } from './Notice';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

const CHOICES: Record<HiddenFeedback, { name: string; effect: string }> = {
  OnlyTheNumber: {
    name: 'How many of them passed',
    effect: 'Enough to know that something is missing, but not what. The usual choice.',
  },
  AfterTheEnd: {
    name: 'Nothing until the end',
    effect: 'Nobody can guess answers by submitting again and again. Afterwards, candidates read how many passed.',
  },
  EachTest: {
    name: 'The verdict of each one',
    effect: 'The most help. But whoever submits often enough can learn something about their content.',
  },
};

/** Decides what candidates hear about hidden tests. A click saves it, and publishing fixes it. */
export function HiddenSetting({ assessment: { id, status, hiddenFeedback }, onChange }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const save = (feedback: HiddenFeedback) =>
    run(async () => onChange(await api.send<Assessment>('PUT', `assessments/${id}/hidden-tests`, { feedback })));
  return (
    <section aria-label="Hidden tests" className="mt-12 max-w-[70ch]">
      <h2 className="mb-3 text-lg font-semibold">Hidden tests</h2>
      {status === 'Draft' ? (
        <fieldset disabled={submission.isPending}>
          <legend className="mb-3">What candidates hear about them after a submission</legend>
          <div className="grid gap-3">
            {(Object.keys(CHOICES) as HiddenFeedback[]).map((choice) => (
              <label key={choice} className="flex cursor-pointer items-baseline gap-2">
                <input
                  type="radio"
                  name="feedback"
                  className="translate-y-0.5 accent-action"
                  checked={choice === hiddenFeedback}
                  onChange={() => void save(choice)}
                />
                <span>
                  {CHOICES[choice].name}
                  <span className="block text-sm text-muted">{CHOICES[choice].effect}</span>
                </span>
              </label>
            ))}
          </div>
        </fieldset>
      ) : (
        <p>Candidates hear after a submission: {CHOICES[hiddenFeedback].name.toLowerCase()}.</p>
      )}
      <p className="mt-3 text-sm text-muted">
        You always see everything.{' '}
        {status === 'Draft'
          ? 'Publishing fixes this choice, because whoever hears more has an easier assessment.'
          : 'This stays as it was published, so it is the same for every candidate.'}
      </p>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
    </section>
  );
}
