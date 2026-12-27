import { useCallback } from 'react';

import type { HiddenTests, Question, Report, SubmissionDetails } from '../api/types';
import { count } from '../domain/format';
import { meaningOf, type Verdict } from '../domain/verdicts';
import { useLoad } from '../hooks/useLoad';
import type { Place } from '../hooks/useSubmissions';
import { useSession } from '../session/session';
import { Button } from './Button';
import { LoadedContent } from './LoadedContent';
import { Sample } from './Sample';
import { TestList } from './TestList';
import { TestOutput, labelOf } from './TestOutput';

interface Props {
  id: string;
  place: Place;
  outcome: Verdict;
  question: Question;
  /** How much longer this language may run. */
  timeFactor: number;
  onReuse: (source: string) => void;
}

/** What happened to a judged submission: every test on one ruler, and what came out. */
export function SubmissionResult({ id, place, outcome, question, timeFactor, onReuse }: Props) {
  const { api } = useSession();
  const load = useCallback(
    () =>
      Promise.all([
        api.send<SubmissionDetails>('GET', `${place}/${id}`),
        api.send<Report>('GET', `${place}/${id}/report`),
      ]),
    [api, place, id],
  );
  const [content, reload] = useLoad(load);
  const limitMs = (question.limits?.wallTimeMs ?? 0) * timeFactor;

  return (
    <LoadedContent content={content} reload={reload}>
      {([submission, report]) => (
        <>
          <p className="max-w-[70ch]">
            {outcome === 'systemError'
              ? 'Caliber could not judge this answer. That is not your fault and costs nothing. Submit it again.'
              : outcome === 'visiblePassed'
                ? 'Every visible test passed.'
                : meaningOf(outcome, question.kind)}
          </p>
          {submission.tests.length > 0 && <TestList tests={submission.tests} limitMs={limitMs} />}
          {submission.hiddenTests && <Hidden tests={submission.hiddenTests} place={place} />}
          {report.compilerOutput?.text && (
            <div className="mt-6">
              <Sample label={labelOf('Compiler', report.compilerOutput)} text={report.compilerOutput.text} />
            </div>
          )}
          <Outputs submission={submission} report={report} question={question} />
          {!report.isAvailable && outcome !== 'systemError' && (
            <p className="mt-6 text-sm text-muted">The output was not recorded. The result counts all the same.</p>
          )}
          <div className="mt-6">
            <Button look="quiet" onClick={() => onReuse(submission.source)}>
              Put this version into the editor
            </Button>
          </div>
        </>
      )}
    </LoadedContent>
  );
}

/** The hidden tests as one number, or a word about when it is told. */
function Hidden({ tests: { passed, total }, place }: { tests: HiddenTests; place: Place }) {
  return (
    <p className="mt-4">
      {passed !== null
        ? `${passed} of ${count(total, 'hidden test')} passed.`
        : `${count(total, 'hidden test')} ran as well. ${
            place === 'practice'
              ? 'In the assessment, you read after the end how many passed.'
              : 'You read how many passed when the assessment is over.'
          }`}
    </p>
  );
}

/** The visible tests that did not pass. A candidate never sees the content of a hidden one. */
function Outputs({ submission, report, question }: { submission: SubmissionDetails; report: Report; question: Question }) {
  // The api sends the visible tests in their order, so the first one belongs to the lowest position.
  const visible = submission.tests.filter(({ isHidden }) => !isHidden);
  return visible.map(({ position, verdict }, index) => {
    const printed = report.tests.find((test) => test.position === position);
    const sample = question.visibleTests[index];
    return verdict !== 'Accepted' && verdict !== 'Skipped' && printed && sample ? (
      <TestOutput
        key={position}
        kind={question.kind}
        position={position}
        expected={sample.expected}
        printed={printed}
        whose="Your"
      />
    ) : null;
  });
}
