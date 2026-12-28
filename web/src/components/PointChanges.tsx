import type { TestEffect } from '../api/types';
import { count, formatPoints } from '../domain/format';
import { OUTCOMES } from '../domain/reviews';

interface Props {
  effect: TestEffect;
  /** Titles of the two columns with points. */
  before: string;
  after: string;
}

/** Everybody whose points are different, with both numbers next to each other. */
export function PointChanges({ effect: { changes, unchanged }, before, after }: Props) {
  if (changes.length === 0) {
    return <p className="mt-2">{unchanged === 0 ? 'Nobody has started yet.' : 'The points of all candidates stay the same.'}</p>;
  }

  const hasDecisions = changes.some(({ outcome }) => outcome !== null);
  return (
    <>
      <div className="mt-3 overflow-x-auto">
        <table className="text-left">
          <thead className="text-sm text-muted">
            <tr className="border-b border-muted">
              <th className="py-2 pr-10 font-normal">Candidate</th>
              <th className="py-2 pr-10 text-right font-normal">{before}</th>
              <th className="py-2 pr-10 text-right font-normal">{after}</th>
              <th className="py-2 pr-10 text-right font-normal">Difference</th>
              {hasDecisions && <th className="py-2 font-normal">Decision</th>}
            </tr>
          </thead>
          <tbody>
            {changes.map((change) => (
              <tr key={change.attemptId} className="border-b border-line">
                <th scope="row" className="py-2 pr-10 font-normal">
                  {change.candidateName}
                </th>
                <td className="py-2 pr-10 text-right font-mono">{formatPoints(change.before)}</td>
                <td className="py-2 pr-10 text-right font-mono font-semibold">{formatPoints(change.after)}</td>
                <td className="py-2 pr-10 text-right font-mono">
                  {change.after > change.before && '+'}
                  {formatPoints(change.after - change.before)}
                </td>
                {hasDecisions && <td className="py-2">{change.outcome && OUTCOMES[change.outcome]}</td>}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="mt-2 text-sm text-muted">
        Points of the whole assessment.{' '}
        {unchanged > 0 && `${count(unchanged, 'other candidate keeps', 'other candidates keep')} the same points. `}
        {hasDecisions && 'A decision never changes by itself, so read again whoever has one.'}
      </p>
    </>
  );
}
