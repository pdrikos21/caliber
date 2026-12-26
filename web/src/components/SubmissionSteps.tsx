import type { SubmittedCode } from '../api/types';
import { formatDuration, formatMoment, formatTime } from '../domain/format';
import { stepsOf } from '../domain/steps';
import { RulerScale } from './TimeRuler';

/** The name, the time and the bar. The scale uses the same columns, so it stands exactly above the bars. */
const COLUMNS = 'grid grid-cols-[1fr_auto] items-center gap-x-4 sm:grid-cols-[13rem_4rem_1fr]';

/** How a submission came to its verdict: every step on one ruler, each one where the last one ended. */
export function SubmissionSteps({ code }: { code: SubmittedCode }) {
  const steps = stepsOf(code);
  if (!steps || code.judgedAt === null) {
    return null;
  }
  // Never 0, because the bars are parts of it.
  const totalMs = Math.max(1, steps.reduce((total, { ms }) => total + ms, 0));
  const percent = (ms: number) => `${(ms / totalMs) * 100}%`;
  return (
    <section className="mt-8">
      <h4 className="font-semibold">From the candidate to the verdict</h4>
      <p className="mt-1 text-sm text-muted">
        {code.rejudgedAt
          ? `Handed in ${formatMoment(code.submittedAt)}, judged again ${formatMoment(code.rejudgedAt)}.`
          : `Handed in at ${formatTime(code.submittedAt)}, judged at ${formatTime(code.judgedAt)}.`}{' '}
        It took {formatDuration(totalMs)}.
      </p>
      <div className={`${COLUMNS} mt-3`}>
        <span className="hidden sm:col-span-2 sm:block" />
        <div className="hidden sm:block">
          <RulerScale scaleMs={totalMs} />
        </div>
      </div>
      <ol>
        {steps.map(({ name, ms, note }, index) => (
          <li key={name} className={`${COLUMNS} border-b border-line py-1.5`}>
            <span>
              {name}
              {note && <span className="block text-sm text-muted">{note}</span>}
            </span>
            <span className="text-right font-mono text-sm">{formatDuration(ms)}</span>
            {/* The numbers say the same, so a screen reader can skip the bar. */}
            <div aria-hidden="true" className="relative hidden h-6 sm:block">
              <span className="absolute inset-x-0 top-1/2 h-px bg-line" />
              <span
                className="absolute inset-y-1.5 min-w-0.5 bg-muted"
                style={{
                  left: percent(steps.slice(0, index).reduce((before, step) => before + step.ms, 0)),
                  width: percent(ms),
                }}
              />
            </div>
          </li>
        ))}
      </ol>
      <p className="mt-2 text-sm text-muted">Each test has a sandbox of its own. Steps of the same kind are added up.</p>
    </section>
  );
}
