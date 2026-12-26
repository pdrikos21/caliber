/**
 * Turns a recording back into the text at any moment. The browser of a candidate wrote it, so it
 * can hold anything: places outside the text must not break the page.
 */
import type { Origin } from '../activity/chunk';
import type { WrittenEdit, WrittenPiece } from '../api/types';

/** A part of a text that nobody typed. Both ends are places between characters. */
export interface Span {
  from: number;
  to: number;
  origin: Origin;
}

/** What stood in the editor at one moment. */
export interface Frame {
  languageKey: string;
  language: string;
  text: string;
  spans: readonly Span[];
  /** Where the last change ended. */
  caret: number;
}

interface Step {
  at: number;
  piece: WrittenPiece;
  /** Null when the editor opened. */
  edit: WrittenEdit | null;
  /** What the edit brings that nobody typed. The places count from its own start. */
  brings: readonly Span[];
}

/** A frame, and the last one of every language. A candidate can go back to a language. */
interface State {
  frame: Frame;
  last: Readonly<Record<string, Frame>>;
}

const EMPTY: Frame = { languageKey: '', language: '', text: '', spans: [], caret: 0 };
/** Every so many steps, the text is kept. So jumping to a moment never starts from the beginning. */
const KEEP_EVERY = 250;
/** A longer pause ends after this time, when pauses are shortened. */
const SHORT_PAUSE_MS = 2_000;
/** A shorter text can be the same by chance. */
const MIN_KNOWN = 20;
/** Old pastes are forgotten at some point, so that a strange recording cannot stop the page. */
const MAX_KNOWN = 50;

/** One answer, from the first change to the last one. */
export class Playback {
  readonly #steps: Step[] = [];
  readonly #kept = new Map<number, State>();
  /** When something came from elsewhere. */
  readonly pastes: readonly number[];

  constructor(pieces: readonly WrittenPiece[]) {
    let at = 0;
    let known: string[] = [];
    const pastes = new Set<number>();
    // Somebody who only looked at a question wrote nothing.
    for (const piece of pieces.filter(({ edits }) => edits.length > 0)) {
      // Two open tabs can write at the same time. Here one follows the other, and time never goes back.
      at = Math.max(at, piece.at);
      this.#steps.push({ at, piece, edit: null, brings: [] });
      for (const edit of piece.edits) {
        at = Math.max(at, edit.at);
        this.#steps.push({ at, piece, edit, brings: bringsOf(edit, known) });
        if (edit.paste === 'Elsewhere') {
          pastes.add(at);
          known = edit.text.trim().length < MIN_KNOWN ? known : [edit.text.trim(), ...known].slice(0, MAX_KNOWN);
        }
      }
    }
    this.pastes = [...pastes];
  }

  get isEmpty(): boolean {
    return this.#steps.length === 0;
  }

  /** The first moment, in milliseconds since the start of the attempt. */
  get start(): number {
    return this.#steps[0]?.at ?? 0;
  }

  /** The last moment. */
  get end(): number {
    return this.#steps.at(-1)?.at ?? 0;
  }

  /** How many steps are done at this moment. The same number means the same frame. */
  stepsAt(moment: number): number {
    let low = 0;
    let high = this.#steps.length;
    while (low < high) {
      const middle = (low + high) >> 1;
      if (this.#steps[middle]!.at <= moment) {
        low = middle + 1;
      } else {
        high = middle;
      }
    }
    return low;
  }

  /** The text after so many steps. */
  frameAfter(steps: number): Frame {
    let done = Math.floor(steps / KEEP_EVERY) * KEEP_EVERY;
    while (done > 0 && !this.#kept.has(done)) {
      done -= KEEP_EVERY;
    }
    let state = this.#kept.get(done) ?? { frame: EMPTY, last: {} };
    for (; done < steps; done++) {
      state = after(state, this.#steps[done]!);
      if ((done + 1) % KEEP_EVERY === 0) {
        this.#kept.set(done + 1, state);
      }
    }
    return state.frame;
  }

  /** Where a playback is after some more time. It ends with the last change. */
  advance(moment: number, ms: number, isShort: boolean): number {
    const steps = this.stepsAt(moment);
    const next = this.#steps[steps];
    const pauseEnd = (this.#steps[steps - 1]?.at ?? 0) + SHORT_PAUSE_MS;
    const isLongPause = isShort && next !== undefined && moment + ms > pauseEnd && next.at > pauseEnd;
    return Math.min(this.end, isLongPause ? next.at : moment + ms);
  }
}

/** Does one step. Nothing that was handed out before changes. */
function after({ frame, last }: State, { piece, edit, brings }: Step): State {
  const { languageKey, language, text } = piece;
  let next: Frame;
  if (edit === null) {
    // The same text as the last time in this language, for example after a reload: its marks are still right.
    const before = last[languageKey];
    next = { languageKey, language, text, spans: before?.text === text ? before.spans : [], caret: text.length };
  } else {
    const from = Math.min(edit.from, frame.text.length);
    const end = Math.min(from + edit.removed, frame.text.length);
    const shift = edit.text.length - (end - from);
    next = {
      ...frame,
      text: frame.text.slice(0, from) + edit.text + frame.text.slice(end),
      spans: [
        // Writing in the middle of a pasted part cuts it in two.
        ...frame.spans.flatMap((span) => [
          ...(span.from < from ? [{ ...span, to: Math.min(span.to, from) }] : []),
          ...(span.to > end ? [{ ...span, from: Math.max(span.from, end) + shift, to: span.to + shift }] : []),
        ]),
        ...brings.map((span) => ({ ...span, from: span.from + from, to: span.to + from })),
      ],
      caret: from + edit.text.length,
    };
  }
  return { frame: next, last: { ...last, [languageKey]: next } };
}

/**
 * What an edit brings that nobody typed. A text from elsewhere stays one, also when it is moved
 * later, or comes back together with an older submission.
 */
function bringsOf({ text, paste }: WrittenEdit, known: readonly string[]): Span[] {
  if (!paste || text === '') {
    return [];
  }
  const plain = text.trim();
  if (paste === 'Elsewhere' || (plain.length >= MIN_KNOWN && known.some((other) => other.includes(plain)))) {
    return [{ from: 0, to: text.length, origin: 'Elsewhere' }];
  }
  const spans: Span[] = [];
  let place = 0;
  const found = known.map((other) => ({ at: text.indexOf(other), length: other.length })).filter(({ at }) => at >= 0);
  for (const { at, length } of found.toSorted((first, second) => first.at - second.at)) {
    if (at >= place) {
      spans.push({ from: place, to: at, origin: 'Own' }, { from: at, to: at + length, origin: 'Elsewhere' });
      place = at + length;
    }
  }
  return [...spans, { from: place, to: text.length, origin: 'Own' as const }].filter(({ from, to }) => from < to);
}
