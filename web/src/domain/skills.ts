/** Skills: what a question asks for, in the words of the company. The api has the same limits. */

/** Highest number of skills of one question. */
export const MAX_SKILLS = 5;
/** Longest name, in characters. */
export const MAX_SKILL_LENGTH = 40;

const isSame = (first: string, second: string) => first.toLowerCase() === second.toLowerCase();

/**
 * Adds what somebody typed to a list. A comma separates two names, and a name that is there already
 * is not added again, whatever its upper and lower case.
 */
export function withSkills(skills: readonly string[], typed: string): string[] {
  const names = typed.split(',').map((name) => name.trim().replace(/\s+/g, ' ')).filter(Boolean);
  return names
    .reduce<string[]>((all, name) => (all.some((known) => isSame(known, name)) ? all : [...all, name]), [...skills])
    .slice(0, MAX_SKILLS);
}

/** The names that a form can still propose. */
export const proposalsFor = (known: readonly string[], skills: readonly string[]): string[] =>
  known.filter((name) => !skills.some((skill) => isSame(skill, name)));

/** How much of the points somebody has. Rounded down, so nobody reads 100% when something is missing. */
export const percentOf = (score: number, points: number): number =>
  // The tiny addition repairs numbers such as 28.999999999999996.
  points > 0 ? Math.floor((100 * score) / points + 1e-9) : 0;
