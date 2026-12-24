import { VerdictMark } from '../components/VerdictMark';
import { VERDICTS, VERDICT_ORDER } from '../domain/verdicts';

/** Reference: what every verdict means. Candidates will reach it from their results. */
export function VerdictsPage() {
  return (
    <>
      <h1 className="text-3xl font-semibold tracking-tight">Verdicts</h1>
      <p className="mt-3 max-w-[65ch] text-muted">
        Every submission ends with one of these. The first test that fails decides which.
      </p>
      <dl className="mt-10 border-t border-line">
        {VERDICT_ORDER.map((verdict) => (
          <div key={verdict} className="border-b border-line px-3 py-4 md:grid md:grid-cols-[18rem_1fr] md:gap-6">
            <dt>
              <VerdictMark verdict={verdict} withName />
            </dt>
            <dd className="mt-1 max-w-[65ch] md:mt-0">{VERDICTS[verdict].meaning}</dd>
          </div>
        ))}
      </dl>
    </>
  );
}
