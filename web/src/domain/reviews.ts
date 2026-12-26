/** What people think of a candidate, in words. The api has the same limits. */
import type { Criterion, DecisionOutcome, Review, ReviewSummary } from '../api/types';
import { count } from './format';

/** Highest number of criteria of one assessment. */
export const MAX_CRITERIA = 12;
export const MAX_NAME_LENGTH = 60;
export const MAX_HINT_LENGTH = 300;
export const MAX_WEIGHT = 100;
/** The smallest and the largest best grade. */
export const SCALE = { min: 3, max: 10 };
/** Longest comment, and longest reason. */
export const MAX_COMMENT_LENGTH = 2000;
export const MAX_NOTE_LENGTH = 10_000;

export const OUTCOMES: Record<DecisionOutcome, string> = {
  Accepted: 'Accepted',
  OnHold: 'On hold',
  Rejected: 'Rejected',
};

/** One line of the form for criteria. The number fields hold text while somebody types. */
export interface CriterionDraft {
  /** Stays the same while the line moves, so the cursor stays in its field. */
  key: number;
  name: string;
  weight: string;
  hint: string;
}

export const draftsOf = (criteria: readonly Pick<Criterion, 'name' | 'weight' | 'hint'>[]): CriterionDraft[] =>
  criteria.map(({ name, weight, hint }, key) => ({ key, name, weight: String(weight), hint: hint ?? '' }));

/** Something to start from. A company changes the words to its own. */
export const EXAMPLE = draftsOf([
  { name: 'Readable code', weight: 40, hint: 'Names, structure and comments. Would you like to maintain it?' },
  { name: 'Problem solving', weight: 40, hint: 'Does the solution fit the problem, and are the edge cases handled?' },
  { name: 'Communication', weight: 20, hint: 'How clearly does the person explain the own solution?' },
]);

/** How much a weight counts, in percent of all of them. Null while somebody types. */
export function shareOf(weight: number, weights: readonly number[]): number | null {
  const total = weights.reduce((sum, value) => sum + value, 0);
  return weights.every((value) => value > 0) ? Math.round((100 * weight) / total) : null;
}

/** Moves the line at this place one place up. */
export const movedUp = <T>(lines: readonly T[], index: number): T[] =>
  lines.map((line, place) => (place === index - 1 ? lines[index]! : place === index ? lines[index - 1]! : line));

/**
 * True when two people see a candidate in a very different way: at least half of the scale lies
 * between them. Then a talk says more than the average.
 */
export const isFarApart = (lowest: number | null, highest: number | null, highestGrade: number): boolean =>
  lowest !== null && highest !== null && highest - lowest >= (highestGrade - 1) / 2;

/** What stands next to the average of a team, or in its place. */
export function teamOf({ scorecardCount, hasOwn }: ReviewSummary): string {
  const opinions = count(scorecardCount, 'opinion');
  return scorecardCount === 0 ? '' : hasOwn ? opinions : `${opinions}, hidden`;
}

/** Whether the newest decision closes the scorecards. */
export const isDecided = ({ decisions }: Review): boolean => decisions.length > 0 && decisions[0]!.outcome !== 'OnHold';

/** Names in a sentence, for example "Iris, Nikos and Rania". */
export const namesOf = (names: readonly string[]): string =>
  names.length < 2 ? (names[0] ?? '') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
