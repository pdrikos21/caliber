/**
 * The measuring element of Caliber: every test is a mark on one shared ruler.
 * Because all rows use the same scale, times can be compared by eye down the page.
 */
import { VERDICTS, type Verdict } from '../domain/verdicts';

/** Right end of the usual ruler. It leaves room to see how far a run passed a 3 second limit. */
const USUAL_SCALE_MS = 3500;
/** Distances between two ticks. The smallest one that gives no more than 40 of them is used. */
const STEPS_MS = [10, 50, 100, 500, 1000, 5000];

/** Position on the ruler as a CSS percentage. Longer times stay at the right end. */
const position = (ms: number, scaleMs: number) => `${(Math.min(ms, scaleMs) / scaleMs) * 100}%`;

/** The scale above the rows: every fifth tick is longer, and every tenth one has a label. */
export function RulerScale({ scaleMs = USUAL_SCALE_MS }: { scaleMs?: number }) {
  const step = STEPS_MS.find((ms) => scaleMs / ms <= 40) ?? 5000;
  const ticks = Array.from({ length: Math.floor(scaleMs / step) + 1 }, (_, index) => index * step);
  return (
    <div aria-hidden="true" className="relative h-7 border-b border-muted">
      {ticks.map((ms) => {
        const labelled = ms % (step * 10) === 0;
        const height = labelled ? 'h-2.5' : ms % (step * 5) === 0 ? 'h-2' : 'h-1';
        return (
          <span key={ms} className="absolute bottom-0" style={{ left: position(ms, scaleMs) }}>
            <span className={`absolute bottom-0 w-px bg-muted ${height}`} />
            {labelled && (
              <span
                className={`absolute bottom-3 whitespace-nowrap font-mono text-xs text-muted ${ms === 0 ? '' : '-translate-x-1/2'}`}
              >
                {ms === 0 ? '0' : `${ms / 1000} s`}
              </span>
            )}
          </span>
        );
      })}
    </div>
  );
}

interface TimeRulerProps {
  timesMs: number[];
  limitMs: number;
  verdict: Verdict;
  /** Right end of the ruler. All rows below one scale need the same. */
  scaleMs?: number;
}

/** One row: the limit as a bracket, like the jaw of a caliper, and one mark per test. */
export function TimeRuler({ timesMs, limitMs, verdict, scaleMs = USUAL_SCALE_MS }: TimeRulerProps) {
  const spoken =
    timesMs.length === 0
      ? 'No test ran.'
      : `Test times ${timesMs.join(', ')} milliseconds, limit ${limitMs} milliseconds.`;
  return (
    <div role="img" aria-label={spoken} className="relative h-6">
      <span className="absolute inset-x-0 top-1/2 h-px bg-line" />
      <span
        className="absolute inset-y-0.5 w-1.5 -translate-x-full border-y border-r border-muted"
        style={{ left: position(limitMs, scaleMs) }}
      />
      {timesMs.map((ms, index) => (
        <span
          // Two tests can take the same time, so the position in the list is the identity.
          key={`${index}-${ms}`}
          className={`absolute inset-y-1 w-0.5 -translate-x-1/2 ${VERDICTS[verdict].markClass}`}
          style={{ left: position(ms, scaleMs) }}
        />
      ))}
    </div>
  );
}
