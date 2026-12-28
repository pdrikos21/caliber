import type { MeasuredTest } from '../api/types';
import { formatMemory } from '../domain/format';
import { verdictOf } from '../domain/verdicts';
import { RulerScale, TimeRuler } from './TimeRuler';
import { VerdictMark } from './VerdictMark';

/** Shared by the scale and every row, so the ruler starts at the same place everywhere. */
const COLUMNS = 'grid grid-cols-[1fr_auto_4.5rem_4.5rem] items-center gap-x-3 sm:grid-cols-[8rem_4rem_4.5rem_4.5rem_1fr] sm:gap-x-4';

interface Props {
  tests: MeasuredTest[];
  /** What the program was allowed to take, already with the factor of its language. */
  limitMs: number;
}

/** One row per test. The ruler leaves a sixth of its length after the limit. */
export function TestList({ tests, limitMs }: Props) {
  const scaleMs = Math.ceil((limitMs * 7) / 6);
  const hasSecrets = tests.some(({ wallTimeMs }) => wallTimeMs === null);
  return (
    <div className="mt-6">
      <div className={COLUMNS}>
        <span className="hidden sm:col-span-4 sm:block" />
        <div className="hidden sm:block">
          <RulerScale scaleMs={scaleMs} />
        </div>
      </div>
      <ol>
        {tests.map(({ position, isHidden, verdict, wallTimeMs, peakMemoryKb, isLeftOut }) => {
          const known = verdictOf(verdict);
          const timesMs = known === 'skipped' || wallTimeMs === null ? [] : [wallTimeMs];
          return (
            <li key={position} className={`${COLUMNS} border-b border-line py-1.5`}>
              <span>
                Test {position} {isHidden && <span className="text-sm text-muted">hidden</span>}
                {isLeftOut && <span className="block text-sm text-limit">does not count</span>}
              </span>
              <VerdictMark verdict={known} />
              <span className="text-right font-mono text-sm">{timesMs.map((ms) => `${ms} ms`)}</span>
              <span className="text-right font-mono text-sm">{peakMemoryKb !== null && formatMemory(peakMemoryKb)}</span>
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
        The bracket is the time limit of {limitMs / 1000} s per test. The memory is the most that the program held at
        once, together with its language.
        {hasSecrets && ' Time and memory of hidden tests are not shown, because they could give them away.'}
      </p>
    </div>
  );
}
