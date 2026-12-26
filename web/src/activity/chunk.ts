/**
 * What the page of a candidate notes, in the words of the api. All times are milliseconds since the
 * start of the attempt.
 */

/** Something that happened besides writing. */
export type Moment = { kind: 'Left' | 'Back'; at: number } | { kind: 'Pasted'; at: number; pasted: PastedText };

/** How much was pasted. The text itself is not in here. */
export interface PastedText {
  questionId: string;
  length: number;
  lines: number;
  /** True when it was copied inside the assessment. */
  isOwn: boolean;
}

/** One change of a text: some characters go, and others come to the same place. */
export interface Splice {
  from: number;
  removed: number;
  text: string;
}

/** Where a text came from that nobody typed. A browser never says more than this. */
export type Origin = 'Own' | 'Elsewhere';

export interface Edit extends Splice {
  at: number;
  /** Missing when it was typed. */
  paste?: Origin;
}

/** The writing between opening an editor and leaving it. */
export interface Piece {
  number: number;
  questionId: string;
  languageId: string;
  /** What was in the editor at first. Missing when an earlier chunk said it. */
  start?: { at: number; text: string };
  edits: Edit[];
}

/** Some seconds of an attempt. */
export interface Chunk {
  /** A new one for every load of the page. */
  session: string;
  /** 0 for the first one. The api keeps the same number only once, and notices a missing one. */
  number: number;
  moments: Moment[];
  pieces: Piece[];
}

/** The longest text that the api takes in one change. */
const MAX_TEXT = 60_000;

/** Cuts a text into parts that the api takes, and never through the middle of a character. */
export function partsOf(text: string): string[] {
  const parts: string[] = [];
  let rest = text;
  while (rest.length > MAX_TEXT) {
    const isHalf = /[\uD800-\uDBFF]/.test(rest[MAX_TEXT - 1]!);
    const end = isHalf ? MAX_TEXT - 1 : MAX_TEXT;
    parts.push(rest.slice(0, end));
    rest = rest.slice(end);
  }
  return [...parts, rest];
}

/** Keys that follow each other so quickly look like one in a playback. */
const SAME_MOMENT_MS = 300;

/**
 * Joins a typed change with the one before it when that loses nothing: letters that continue a word,
 * or characters that go one after the other. It keeps a busy hour small.
 * @returns False when it has to stand for itself.
 */
export function joinEdits(last: Edit | undefined, next: Edit): boolean {
  if (!last || last.paste || next.paste || next.at - last.at > SAME_MOMENT_MS) {
    return false;
  }
  if (next.removed === 0 && last.text !== '' && next.from === last.from + last.text.length) {
    last.text += next.text;
    return true;
  }
  if (next.text === '' && last.text === '' && next.from + next.removed === last.from) {
    last.from = next.from;
    last.removed += next.removed;
    return true;
  }
  return false;
}
