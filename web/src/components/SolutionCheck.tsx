import { useCallback } from 'react';

import type { AuthoredQuestion, CatalogueLanguage, Report, SolutionCheck as Check } from '../api/types';
import { meaningOf, outcomeOf } from '../domain/verdicts';
import { useLoad } from '../hooks/useLoad';
import { useSolutionCheck } from '../hooks/useSolutionCheck';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { JudgedTests } from './JudgedTests';
import { LoadedContent } from './LoadedContent';
import { Problem } from './Notice';
import { VerdictMark } from './VerdictMark';

interface Props {
  question: AuthoredQuestion;
  language: CatalogueLanguage;
  /** True for people who may change the question. */
  isOwn: boolean;
}

/** Whether the reference solution passes the tests, while it is judged and afterwards. */
export function SolutionCheck({ question, language, isOwn }: Props) {
  const [check, checkAgain] = useSolutionCheck(question.id);
  const [submission, run] = useSubmit();
  const outcome = check && outcomeOf(check);
  if (!outcome) {
    return (
      <p role="status" className="mt-4">
        Caliber is running it against the tests.
      </p>
    );
  }
  return (
    <div className="mt-4">
      <VerdictMark verdict={outcome} withName />
      <p className="mt-2 max-w-[70ch]">
        {outcome === 'accepted'
          ? 'It passes every test within the limits, so the tests can be trusted.'
          : outcome === 'systemError'
            ? 'Caliber could not judge it. That is not the fault of the solution, so it has to be checked again.'
            : `${meaningOf(outcome, question.kind)} Either the solution or a test is wrong. Until this is corrected, no assessment with this question can be published.`}
      </p>
      {/* Also when it passes: its time and memory help to choose the limits of the question. */}
      {outcome !== 'systemError' && (
        <Details question={question} check={check} timeFactor={language.timeMultiplier} />
      )}
      {isOwn && (
        <div className="mt-4">
          {submission.problem && (
            <div className="mb-4 max-w-[70ch]">
              <Problem>{submission.problem}</Problem>
            </div>
          )}
          <Button look="quiet" disabled={submission.isPending} onClick={() => void run(checkAgain)}>
            Check it again
          </Button>
        </div>
      )}
    </div>
  );
}

function Details({ question, check, timeFactor }: { question: AuthoredQuestion; check: Check; timeFactor: number }) {
  const { api } = useSession();
  const load = useCallback(() => api.send<Report>('GET', `problems/${question.id}/check/report`), [api, question.id]);
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {(report) => (
        <JudgedTests
          question={question}
          tests={check.tests}
          report={report}
          timeFactor={timeFactor}
          whose="The solution's"
        />
      )}
    </LoadedContent>
  );
}
