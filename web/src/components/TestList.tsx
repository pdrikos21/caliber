import type { SubmissionDetails } from '../api/types';
import { verdictOf } from '../domain/verdicts';
import { RulerScale, TimeRuler } from './TimeRuler';
import { VerdictMark } from './VerdictMark';

/** Shared by the scale and every row, so the ruler starts at the same place everywhere. */
const COLUMNS = 'grid grid-cols-[1fr_auto_auto] items-center gap-x-4 sm:grid-cols-[8rem_4rem_5rem_1fr]';

interface Props {
  tests: SubmissionDetails['tests'];
  /** What the program was allowed to take, already with the factor of its language. */
  limitMs: number;
}

/** One row per test. The ruler leaves a sixth of its length after the limit. */
export function TestList({ tests, limitMs }: Props) {
  const scaleMs = Math.ceil((limitMs * 7) / 6);
  const hasSecretTimes = tests.some(({ wallTimeMs }) => wallTimeMs === null);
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
          const timesMs = known === 'skipped' || wallTimeMs === null ? [] : [wallTimeMs];
          return (
            <li key={position} className={`${COLUMNS} border-b border-line py-1.5`}>
              <span>
                Test {position} {isHidden && <span className="text-sm text-muted">hidden</span>}
              </span>
              <VerdictMark verdict={known} />
              <span className="text-right font-mono text-sm">{timesMs.map((ms) => `${ms} ms`)}</span>
              <div className="hidden sm:block">
                {wallTimeMs !== null && (
                  <TimeRuler timesMs={timesMs} limitMs={limitMs} verdict={known} scaleMs={scaleMs} />
                )}
              </div>
            </li>
          );
        })}
      </ol>
      <p className="mt-2 text-sm text-muted">
        The bracket is the time limit of {limitMs / 1000} s per test.
        {hasSecretTimes && ' The time of hidden tests is not shown, because it could give them away.'}
      </p>
    </div>
  );
}
