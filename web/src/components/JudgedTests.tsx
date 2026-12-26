import { useState } from 'react';

import type { AuthoredQuestion, Report, SubmissionDetails } from '../api/types';
import { count } from '../domain/format';
import { Button } from './Button';
import { Sample } from './Sample';
import { TestList } from './TestList';
import { TestOutput, labelOf } from './TestOutput';

/** Failed tests that are shown at once. Often all of them fail for the same reason. */
const FIRST_FAILURES = 3;

interface Props {
  /** The version of the question that was judged. */
  question: AuthoredQuestion;
  tests: SubmissionDetails['tests'];
  report: Report;
  /** How much longer the language may run. */
  timeFactor: number;
  /** Whose program it was, for example "The candidate's". */
  whose: string;
}

/** Everything about a judging, for people who may see the hidden tests as well. */
export function JudgedTests({ question, tests, report, timeFactor, whose }: Props) {
  const [showsAll, setShowsAll] = useState(false);
  const failed = tests.filter(({ verdict }) => verdict !== 'Accepted' && verdict !== 'Skipped');
  const shown = showsAll ? failed : failed.slice(0, FIRST_FAILURES);
  return (
    <>
      {tests.length > 0 && question.limits && (
        <TestList tests={tests} limitMs={question.limits.wallTimeMs * timeFactor} />
      )}
      {report.compilerOutput?.text && (
        <div className="mt-6">
          <Sample label={labelOf('Compiler', report.compilerOutput)} text={report.compilerOutput.text} />
        </div>
      )}
      {failed.length > 0 && !report.isAvailable && (
        <p className="mt-6 text-sm text-muted">The output was not recorded. The result counts all the same.</p>
      )}
      {shown.map(({ position }) => {
        const printed = report.tests.find((test) => test.position === position);
        // The positions start at 1 and follow the order of the tests.
        const test = question.tests[position - 1];
        return printed && test ? (
          <TestOutput
            key={position}
            kind={question.kind}
            position={position}
            input={test.input}
            expected={test.expected}
            printed={printed}
            whose={whose}
          />
        ) : null;
      })}
      {report.isAvailable && shown.length < failed.length && (
        <div className="mt-6">
          <Button look="quiet" onClick={() => setShowsAll(true)}>
            Show {count(failed.length - shown.length, 'more failed test')}
          </Button>
        </div>
      )}
    </>
  );
}
