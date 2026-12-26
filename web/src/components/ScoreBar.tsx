import { formatPoints } from '../domain/format';
import { percentOf } from '../domain/skills';

interface Props {
  score: number;
  points: number;
  /** False for the lower one of two, so the higher one stands out. */
  isStrong?: boolean;
}

/** A share of some points: as a percentage, in points and as a bar. All bars have the same scale. */
export function ScoreBar({ score, points, isStrong = true }: Props) {
  const percent = percentOf(score, points);
  return (
    <div>
      <p className="flex flex-wrap items-baseline justify-between gap-x-4">
        <span className={`font-mono ${isStrong ? 'font-semibold' : 'text-muted'}`}>{percent}%</span>{' '}
        <span className="font-mono text-sm text-muted">
          {formatPoints(score)} / {points}
        </span>
      </p>
      {/* The numbers say the same, so a screen reader can skip the bar. */}
      <div aria-hidden="true" className="mt-1 h-1.5 border border-line">
        <div className={`h-full ${isStrong ? 'bg-ink' : 'bg-muted'}`} style={{ width: `${percent}%` }} />
      </div>
    </div>
  );
}
