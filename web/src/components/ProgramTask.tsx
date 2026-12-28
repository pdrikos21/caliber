import type { Question } from '../api/types';
import { count } from '../domain/format';
import { ExpectedAnswer } from './ExpectedAnswer';
import { Sample } from './Sample';

/** What a solution has to do on examples, and how much it may use. */
export function ProgramTask({ question }: { question: Question }) {
  const { kind, visibleTests, hiddenTestCount, leftOutTests, languages, limits, orderMatters } = question;
  const isSql = kind === 'Sql';
  return (
    <>
      <h2 className="mt-10 text-lg font-semibold">Tests that you can see</h2>
      {isSql && (
        <p className="mt-1 max-w-[70ch] text-muted">
          Each test has tables of its own. The order of the rows {orderMatters ? 'counts' : 'does not count'}. The names of
          the columns never count.
        </p>
      )}
      <ol className="mt-4 grid gap-4">
        {visibleTests.map(({ position, input, expected }) => (
          // The number is the one that a result names as well.
          <li key={position} className="grid gap-4 sm:grid-cols-2">
            <Sample label={`${isSql ? 'Tables' : 'Input'} ${position}`} text={input} />
            <ExpectedAnswer kind={kind} prefix="Expected" number={position} text={expected} />
          </li>
        ))}
      </ol>
      {hiddenTestCount > 0 && (
        <p className="mt-4 text-muted">
          {count(hiddenTestCount, 'more test')} {hiddenTestCount === 1 ? 'is hidden. It counts' : 'are hidden. They count'} as well.
        </p>
      )}
      {leftOutTests > 0 && (
        <p className="mt-4 text-muted">
          The company has taken {count(leftOutTests, 'test')} out, because{' '}
          {leftOutTests === 1 ? 'it was wrong. It counts' : 'they were wrong. They count'} for nobody.
        </p>
      )}
      {limits && (
        <>
          <h2 className="mt-10 text-lg font-semibold">Limits per test</h2>
          <table className="mt-4 text-left">
            <thead className="text-sm text-muted">
              <tr className="border-b border-muted">
                <th className="py-2 pr-10 font-normal">Language</th>
                <th className="py-2 pr-10 text-right font-normal">Time</th>
                <th className="py-2 text-right font-normal">Memory</th>
              </tr>
            </thead>
            <tbody>
              {languages.map(({ id, displayName, version, timeMultiplier }) => (
                <tr key={id} className="border-b border-line">
                  <th scope="row" className="py-2 pr-10 font-normal">
                    {displayName} <span className="text-sm text-muted">{version}</span>
                  </th>
                  <td className="py-2 pr-10 text-right font-mono">{(limits.wallTimeMs * timeMultiplier) / 1000} s</td>
                  <td className="py-2 text-right font-mono">{limits.memoryMb} MB</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </>
  );
}
