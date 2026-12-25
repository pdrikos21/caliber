import { Link } from 'react-router';

import { TRIAL } from '../data/trial';
import { RulerScale, TimeRuler } from './TimeRuler';
import { VerdictMark } from './VerdictMark';

/** One program for each thing that can happen: correct, wrong, too slow, too greedy, broken. */
const SHOWN = ['cpp-sum', 'py-negatives', 'py-loop', 'py-memory', 'cpp-broken'];

/** What Caliber does, shown with five recorded runs instead of a description. */
export function RulerPreview() {
  const programs = TRIAL.programs.filter((program) => SHOWN.includes(program.id));
  return (
    <section aria-labelledby="preview-title">
      <h2 id="preview-title" className="text-lg font-semibold">
        Every solution is run and timed
      </h2>
      <p className="mt-2 max-w-[55ch] text-muted">
        Five real programs from our own trial. A mark is one test, and the bracket is the time limit.
      </p>
      <div className="mt-6">
        <RulerScale />
        <ul>
          {programs.map(({ id, name, environment, verdict, timesMs }) => (
            <li key={id} className="border-b border-line py-2">
              <div className="flex items-baseline justify-between gap-4 text-sm">
                <span>
                  {name} <span className="text-muted">{environment.language}</span>
                </span>
                <VerdictMark verdict={verdict} />
              </div>
              <TimeRuler timesMs={timesMs} limitMs={environment.limitMs} verdict={verdict} />
            </li>
          ))}
        </ul>
      </div>
      <Link to="/trial" className="mt-4 inline-block text-sm text-action underline underline-offset-4">
        See the whole trial
      </Link>
    </section>
  );
}
