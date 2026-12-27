/** What a comparison of solutions covers, in words. */
import type { Similarity } from '../api/types';
import { count } from './format';

/** One sentence for everything that the reader has to know about the list, and none for what did not happen. */
export function notesOf({ from, compared, notTold, notJudged, tooShort, leftOut, pairCount, pairs }: Similarity): string[] {
  const notes = [`${count(compared, 'finished candidate')} compared. Pairs count from ${from}% on.`];
  if (notTold > 0) {
    notes.push(`${count(notTold, 'other candidate')} left out, because nobody told them about it before they started.`);
  }
  if (notJudged > 0) {
    notes.push(`${count(notJudged, 'candidate')} left out, because you have not judged them yet. Hand in your scorecards first.`);
  }
  if (tooShort > 0) {
    notes.push(`${count(tooShort, 'solution')} left out, because so little code proves nothing.`);
  }
  if (leftOut > 0) {
    notes.push(`${count(leftOut, 'older solution')} left out, because only the newest 200 of a question are compared.`);
  }
  if (pairCount > pairs.length) {
    notes.push(`${pairCount} pairs found. These are the ${pairs.length} most similar ones.`);
  }
  return notes;
}
