import type { SkillResult } from '../api/types';
import { ScoreBar } from './ScoreBar';

/** The points of one candidate per skill. */
export function SkillResults({ skills }: { skills: SkillResult[] }) {
  return (
    <section aria-label="Points per skill" className="mt-10">
      <h2 className="border-b border-muted pb-2 text-lg font-semibold">Points per skill</h2>
      <dl className="mt-4 grid gap-x-10 gap-y-5 sm:grid-cols-2 lg:grid-cols-3">
        {skills.map(({ name, score, points }) => (
          <div key={name}>
            <dt>{name}</dt>
            <dd>
              <ScoreBar score={score} points={points} />
            </dd>
          </div>
        ))}
      </dl>
      <SkillNote />
    </section>
  );
}

/** Belongs under every list of skills, or somebody would add them up. */
export function SkillNote() {
  return (
    <p className="mt-4 max-w-[70ch] text-sm text-muted">
      A question with two skills counts for both, so the points of the skills do not add up to the total. A skill with few
      points says little.
    </p>
  );
}
