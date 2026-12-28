import type { Attempt, HiddenFeedback } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { CompanyNotice } from '../components/CompanyNotice';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { count, formatMoment } from '../domain/format';
import { useSubmit } from '../hooks/useSubmit';

/** What candidates hear about hidden tests, in the words for them. */
const ABOUT_HIDDEN: Record<HiddenFeedback, string> = {
  EachTest: 'You read the verdict of each one, but not what it contains.',
  OnlyTheNumber: 'You read how many of them passed, but not which.',
  AfterTheEnd: 'While your time runs, you read only about the visible ones. After the end, you read how many hidden ones passed.',
};

/** The last page before the clock runs: what to expect, and one button. */
export function StartAttempt({ attempt, onStart }: { attempt: Attempt; onStart: () => Promise<void> }) {
  const [submission, run] = useSubmit();
  const { isTimedPerQuestion } = attempt;
  const minutes = count(attempt.durationMinutes, 'minute');

  if (!attempt.canStart) {
    return (
      <>
        <PageHeading title={attempt.title}>
          {attempt.organizationName} closed this assessment, so it cannot start any more.
        </PageHeading>
        <div className="mt-8">
          <ButtonLink look="quiet" to="/attempts">
            Back to my assessments
          </ButtonLink>
        </div>
      </>
    );
  }
  return (
    <>
      <PageHeading title={attempt.title}>
        For {attempt.organizationName}. You have {minutes} for {count(attempt.questionCount, 'question')} worth{' '}
        {count(attempt.totalPoints, 'point')}.{isTimedPerQuestion && ' Every question has a time of its own.'}
      </PageHeading>
      <h2 className="mt-10 text-lg font-semibold">Good to know before you start</h2>
      <ul className="mt-4 grid max-w-[65ch] list-disc gap-2 pl-6">
        <li>The clock starts at once and never stops, also when you close this page.</li>
        {attempt.extraMinutes > 0 && (
          <li>
            Your time includes {count(attempt.extraMinutes, 'extra minute')} that {attempt.organizationName} gave to you alone.
          </li>
        )}
        <li>Your answers are kept on the server. After a reload, you go on where you were.</li>
        {isTimedPerQuestion ? (
          <>
            <li>The questions come one after the other. You see the next one only when it opens.</li>
            <li>A question closes when its time is over or when you go on. You cannot come back to it.</li>
            <li>The next question then opens at once. Time that was left is not added to it.</li>
          </>
        ) : (
          <li>You can answer the questions in any order.</li>
        )}
        <li>A program or a query counts only after you submit it. You can submit as often as you like, and the best one counts.</li>
        <li>Some tests of a program or a query are hidden. {ABOUT_HIDDEN[attempt.hiddenFeedback]}</li>
        <li>A multiple choice answer is saved with the click, and the last choice counts.</li>
        <li>A wrong answer never costs points.</li>
        {attempt.deletesAfterDays !== null && (
          <li>Everything about this attempt is deleted {count(attempt.deletesAfterDays, 'day')} after you finish.</li>
        )}
      </ul>
      <CompanyNotice attempt={attempt} />
      {attempt.offersPractice && (
        <section aria-label="Practice" className="mt-10 max-w-[65ch]">
          <h2 className="text-lg font-semibold">Try it first</h2>
          <p className="mt-4 mb-4">
            Get to know the editor and the judge with a small task. The clock does not run, nothing counts, and{' '}
            {attempt.organizationName} sees nothing of it.
          </p>
          <ButtonLink look="quiet" to={`/attempts/${attempt.id}/practice`}>
            Practise before you start
          </ButtonLink>
        </section>
      )}
      {submission.problem && (
        <div className="mt-8 max-w-[65ch]">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-10">
        <Button disabled={submission.isPending} onClick={() => void run(onStart)}>
          {isTimedPerQuestion ? 'Start with question 1' : `Start my ${minutes}`}
        </Button>
        <p className="mt-3 text-sm text-muted">You can also start later, before {formatMoment(attempt.startBefore)}.</p>
      </div>
    </>
  );
}
