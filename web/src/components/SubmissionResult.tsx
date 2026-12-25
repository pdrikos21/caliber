import { useCallback } from 'react';

import type { Output, Question, Report, SubmissionDetails } from '../api/types';
import { VERDICTS, verdictOf, type Verdict } from '../domain/verdicts';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { Button } from './Button';
import { LoadedContent } from './LoadedContent';
import { Sample } from './Sample';
import { RulerScale, TimeRuler } from './TimeRuler';
import { VerdictMark } from './VerdictMark';

/** Shared by the scale and every row, so the ruler starts at the same place everywhere. */
const COLUMNS = 'grid grid-cols-[1fr_auto_auto] items-center gap-x-4 sm:grid-cols-[8rem_4rem_5rem_1fr]';

interface Props {
  id: string;
  outcome: Verdict;
  question: Question;
  /** How much longer this language may run. */
  timeFactor: number;
  onReuse: (source: string) => void;
}

/** What happened to a judged submission: every test on one ruler, and what the program printed. */
export function SubmissionResult({ id, outcome, question, timeFactor, onReuse }: Props) {
  const { api } = useSession();
  const load = useCallback(
    () =>
      Promise.all([
        api.send<SubmissionDetails>('GET', `submissions/${id}`),
        api.send<Report>('GET', `submissions/${id}/report`),
      ]),
    [api, id],
  );
  const [content, reload] = useLoad(load);
  const limitMs = (question.limits?.wallTimeMs ?? 0) * timeFactor;

  return (
    <LoadedContent content={content} reload={reload}>
      {([submission, report]) => (
        <>
          <p className="max-w-[70ch]">
            {outcome === 'systemError'
              ? 'Caliber could not judge this program. That is not your fault and costs nothing. Submit it again.'
              : VERDICTS[outcome].meaning}
          </p>
          {submission.tests.length > 0 && <Tests tests={submission.tests} limitMs={limitMs} />}
          {report.compilerOutput?.text && (
            <div className="mt-6">
              <Sample label={labelOf('Compiler', report.compilerOutput)} text={report.compilerOutput.text} />
            </div>
          )}
          <Outputs submission={submission} report={report} question={question} />
          {!report.isAvailable && outcome !== 'systemError' && (
            <p className="mt-6 text-sm text-muted">What the program printed was not recorded. The result counts all the same.</p>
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

/** One row per test. The ruler leaves a sixth of its length after the limit. */
function Tests({ tests, limitMs }: { tests: SubmissionDetails['tests']; limitMs: number }) {
  const scaleMs = Math.ceil((limitMs * 7) / 6);
  return (
    <div className="mt-6">
      <div className={COLUMNS}>
        <span className="hidden sm:col-span-3 sm:block" />
        <div className="hidden sm:block">
          <RulerScale scaleMs={scaleMs} />
        </div>
      </div>
      <ol>
        {tests.map(({ position, isHidden, verdict, wallTimeMs }) => {
          const known = verdictOf(verdict);
          const hasRun = known !== 'skipped';
          return (
            <li key={position} className={`${COLUMNS} border-b border-line py-1.5`}>
              <span>
                Test {position} {isHidden && <span className="text-sm text-muted">hidden</span>}
              </span>
              <VerdictMark verdict={known} />
              <span className="text-right font-mono text-sm">{hasRun ? `${wallTimeMs} ms` : ''}</span>
              <div className="hidden sm:block">
                <TimeRuler timesMs={hasRun ? [wallTimeMs] : []} limitMs={limitMs} verdict={known} scaleMs={scaleMs} />
              </div>
            </li>
          );
        })}
      </ol>
      <p className="mt-2 text-sm text-muted">The bracket is the time limit of {limitMs / 1000} s per test.</p>
    </div>
  );
}

/** For every visible test that did not pass: what was expected, and what the program printed. */
function Outputs({ submission, report, question }: { submission: SubmissionDetails; report: Report; question: Question }) {
  const failed = submission.tests.filter(
    ({ isHidden, verdict }) => !isHidden && verdict !== 'Accepted' && verdict !== 'Skipped',
  );
  // The api sends the visible tests in their order, so the first one belongs to the lowest position.
  const visible = submission.tests.filter(({ isHidden }) => !isHidden);
  return failed.map(({ position }) => {
    const printed = report.tests.find((test) => test.position === position);
    const sample = question.visibleTests[visible.findIndex((test) => test.position === position)];
    if (!printed || !sample) {
      return null;
    }
    return (
      <section key={position} aria-label={`Test ${position}`} className="mt-6 grid gap-4 sm:grid-cols-2">
        <Sample label={`Test ${position}, expected output`} text={sample.expected} />
        <Sample label={labelOf('Your output', printed.stdout)} text={printed.stdout.text || '(nothing)'} />
        {printed.stderr.text && (
          <div className="min-w-0 sm:col-span-2">
            <Sample label={labelOf(`Error output, exit code ${printed.exitCode ?? 'unknown'}`, printed.stderr)} text={printed.stderr.text} />
          </div>
        )}
      </section>
    );
  });
}

const labelOf = (name: string, { isCut }: Output) => (isCut ? `${name}, only the beginning` : name);
