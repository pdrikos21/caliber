/** When the data of candidates is deleted. */
import type { RankingEntry } from '../api/types';

const DAY_MS = 86_400_000;

/** Two weeks are enough to notice it and to save a report. */
const SOON_MS = 14 * DAY_MS;

/** How many candidates are deleted soon and when the first one goes, or null. */
export function soonDeleted(candidates: Pick<RankingEntry, 'deletesAt'>[], now: number): { amount: number; first: string } | null {
  const soon = candidates.flatMap(({ deletesAt }) => (deletesAt !== null && Date.parse(deletesAt) < now + SOON_MS ? [deletesAt] : []));
  const first = soon.toSorted((a, b) => Date.parse(a) - Date.parse(b))[0];
  return first === undefined ? null : { amount: soon.length, first };
}
