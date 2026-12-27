import type { Assessment } from '../api/types';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { CheckField } from './FormFields';
import { Problem } from './Notice';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

/** Decides whether interviewers judge before they see hints. One switch, so a click saves it. */
export function HintsSetting({ assessment: { id, hintsAfterJudging, criteria }, onChange }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const save = (afterJudging: boolean) =>
    run(async () => onChange(await api.send<Assessment>('PUT', `assessments/${id}/hints`, { afterJudging })));
  return (
    <section aria-label="Judging first" className="mt-12 max-w-[70ch]">
      <h2 className="mb-3 text-lg font-semibold">Judging first</h2>
      <CheckField
        label="Recordings and similar solutions open after the own scorecard"
        checked={hintsAfterJudging}
        disabled={submission.isPending}
        onChange={(event) => void save(event.target.checked)}
      />
      <p className="mt-1 text-sm text-muted">
        Whoever knows that somebody pasted reads the same code differently. So everybody judges the answers first. Whoever
        gives no grades can say so on the page of the candidate, and sees everything at once.
        {criteria.length === 0 && ' This assessment has no criteria yet, so nobody can give grades, and nothing is held back.'}
      </p>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
    </section>
  );
}
