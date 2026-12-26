import type { AwayTime } from '../api/types';

interface Props {
  /** Both ends, in milliseconds since the start of the attempt. */
  from: number;
  to: number;
  away: readonly AwayTime[];
  /** When something came from elsewhere. */
  pastes: readonly number[];
  /** When a solution was submitted. */
  submitted: readonly number[];
}

/**
 * What happened, on one line of time: a block while the page was not in front, a bar for a paste
 * and a small mark for a submission. Words next to it always say the same.
 */
export function ActivityRuler({ from, to, away, pastes, submitted }: Props) {
  // Never 0, because everything is a part of it.
  const length = Math.max(1, to - from);
  const place = (at: number) => `${((at - from) / length) * 100}%`;
  const isInside = (at: number) => at >= from && at <= to;
  return (
    <div aria-hidden="true" className="relative h-6">
      <span className="absolute inset-x-0 top-1/2 h-px bg-muted" />
      {away
        .filter((time) => time.to > from && time.from < to)
        .map((time) => {
          const start = Math.max(from, time.from);
          return (
            <span
              key={time.from}
              className="absolute inset-y-1.5 min-w-0.5 border border-muted bg-raised"
              style={{ left: place(start), width: `${((Math.min(to, time.to) - start) / length) * 100}%` }}
            />
          );
        })}
      {pastes.filter(isInside).map((at) => (
        <span key={at} className="absolute inset-y-0 w-0.5 -translate-x-1/2 bg-pasted" style={{ left: place(at) }} />
      ))}
      {submitted.filter(isInside).map((at) => (
        <span key={at} className="absolute bottom-0 size-1.5 -translate-x-1/2 bg-ink" style={{ left: place(at) }} />
      ))}
    </div>
  );
}

/** What the marks mean. Only those that can be there are explained. */
export function ActivityLegend({ hasAway, hasSubmitted }: { hasAway: boolean; hasSubmitted: boolean }) {
  return (
    <ul className="flex flex-wrap gap-x-6 gap-y-1 text-sm text-muted">
      {hasAway && (
        <li className="flex items-center gap-2">
          <span aria-hidden="true" className="h-3 w-5 border border-muted bg-raised" />
          Page not in front
        </li>
      )}
      <li className="flex items-center gap-2">
        <span aria-hidden="true" className="h-4 w-0.5 bg-pasted" />
        Pasted from elsewhere
      </li>
      {hasSubmitted && (
        <li className="flex items-center gap-2">
          <span aria-hidden="true" className="size-1.5 bg-ink" />
          Submitted
        </li>
      )}
    </ul>
  );
}
