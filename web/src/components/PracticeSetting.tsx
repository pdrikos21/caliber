import type { Assessment } from '../api/types';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { CheckField } from './FormFields';
import { Problem } from './Notice';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

/** Decides whether candidates can practise before the clock starts. One switch, so a click saves it. */
export function PracticeSetting({ assessment: { id, hasPractice, questions }, onChange }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const save = (isOffered: boolean) =>
    run(async () => onChange(await api.send<Assessment>('PUT', `assessments/${id}/practice`, { isOffered })));
  return (
    <section aria-label="Practice" className="mt-12 max-w-[70ch]">
      <h2 className="mb-3 text-lg font-semibold">Practice</h2>
      <CheckField
        label="Candidates can try the editor before their time starts"
        checked={hasPractice}
        disabled={submission.isPending}
        onChange={(event) => void save(event.target.checked)}
      />
      <p className="mt-1 text-sm text-muted">
        They get a small task of Caliber in the languages of your questions, and learn how to submit and how to read the
        result. It has no points, and you do not see what they write there.
        {questions.length > 0 &&
          questions.every(({ kind }) => kind === 'MultipleChoice') &&
          ' This assessment has only multiple choice so far, so there is nothing to practise.'}
      </p>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
    </section>
  );
}
