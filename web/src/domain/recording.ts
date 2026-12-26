/** What a recording says, in words. */
import type { RecordedEvents, RecordingState } from '../api/types';
import { ApiError } from '../api/errors';
import { count, formatSpan } from './format';

/** Something that happened besides writing, as one line of a list. */
export interface Happening {
  at: number;
  text: string;
  /** Only a paste belongs to a question. */
  questionId: string | null;
}

/** Everything in the order in which it happened. */
export function happeningsOf({ away, pastes }: RecordedEvents): Happening[] {
  return [
    ...away.map(({ from, to }) => ({ at: from, text: `Away for ${formatSpan(to - from)}`, questionId: null })),
    ...pastes.map(({ at, questionId, length, lines, isOwn }) => ({
      at,
      text: `Pasted ${count(length, 'character')} in ${count(lines, 'line')}, copied ${isOwn ? 'inside the assessment' : 'elsewhere'}`,
      questionId,
    })),
  ].toSorted((first, second) => first.at - second.at);
}

/** The same in one or two sentences. */
export function summaryOf({ away, pastes }: RecordedEvents): string {
  const awayMs = away.reduce((sum, { from, to }) => sum + to - from, 0);
  const foreign = pastes.filter(({ isOwn }) => !isOwn);
  const characters = foreign.reduce((sum, { length }) => sum + length, 0);
  return [
    away.length === 0
      ? 'The page stayed in front the whole time.'
      : `Away from the page ${count(away.length, 'time')}, ${formatSpan(awayMs)} altogether.`,
    foreign.length === 0
      ? 'Nothing was pasted from elsewhere.'
      : `${count(foreign.length, 'paste')} from elsewhere, ${count(characters, 'character')} altogether.`,
  ].join(' ');
}

/** What the reader has to know about gaps, or null when there are none. */
export function gapOf(state: RecordingState, isBroken = false): string | null {
  if (state === 'Cut') {
    return 'There was more than Caliber keeps of one attempt, so the end is missing.';
  }
  return isBroken ? 'A part of it never arrived, so some of the writing is missing.' : null;
}

/** Passes a recording on. One that cannot be read right now becomes a failure, so the page offers to try again. */
export function readable<T extends { state: RecordingState }>(recording: T): T {
  if (recording.state === 'Unavailable') {
    throw new ApiError('The recording cannot be read right now. The points do not depend on it.', 503);
  }
  return recording;
}
