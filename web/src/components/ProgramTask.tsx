import type { Question } from '../api/types';
import { count } from '../domain/format';

/** What a solution has to do on examples, and how much it may use. */
export function ProgramTask({ question }: { question: Question }) {
  const { visibleTests, hiddenTestCount, languages, limits } = question;
  return (
    <>
      <h2 className="mt-10 text-lg font-semibold">Tests that you can see</h2>
      <ol className="mt-4 grid gap-4">
        {visibleTests.map(({ input, expected }, index) => (
          // The tests have no name of their own, and their order never changes.
          <li key={index} className="grid gap-4 md:grid-cols-2">
            <Sample label={`Input ${index + 1}`} text={input} />
            <Sample label={`Expected output ${index + 1}`} text={expected} />
          </li>
        ))}
      </ol>
      {hiddenTestCount > 0 && (
        <p className="mt-4 text-muted">
          {count(hiddenTestCount, 'more test')} {hiddenTestCount === 1 ? 'is' : 'are'} hidden. They count as well.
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

/** Text exactly as the program reads or prints it. */
function Sample({ label, text }: { label: string; text: string }) {
  return (
    <div className="min-w-0">
      <p className="text-sm text-muted">{label}</p>
      <pre className="mt-1 max-h-60 overflow-auto rounded-panel border border-line bg-surface p-3 font-mono text-sm leading-6">
        {text}
      </pre>
    </div>
  );
}
