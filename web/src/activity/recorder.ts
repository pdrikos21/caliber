import { ApiError } from '../api/errors';
import { joinEdits, partsOf, type Chunk, type Edit, type Moment, type Origin, type Piece, type Splice } from './chunk';

/** What the candidate was told, and so what may be noted. */
export interface Announced {
  events: boolean;
  writing: boolean;
}

interface Options extends Announced {
  /** When the attempt started, by the clock of the server. */
  startedAt: number;
  /** Hands a chunk to the api. Urgent means that the page is about to go away. */
  send: (chunk: Chunk, isUrgent: boolean) => Promise<unknown>;
}

/** The api takes no later time. Only a clock that is set wrong comes this far. */
const DAY_MS = 24 * 60 * 60 * 1000;
const SEND_EVERY_MS = 10_000;
/** A chunk with more than this is closed, and the next one begins. The api takes a little more. */
const MAX_EDITS = 2_000;
const MAX_LENGTH = 150_000;
/** How many copied texts are remembered, to recognise them when they are pasted again. */
const MAX_COPIED = 20;

/**
 * Notes what happens on the page of a candidate: only what was announced, and never what is outside
 * of it. It must not disturb anybody. So a failure is never shown, and everything waits here until
 * the network is back.
 */
export class Recorder {
  readonly #options: Options;
  readonly #session = crypto.randomUUID();
  /** Closed chunks that the api does not have yet, in order. */
  #waiting: Chunk[] = [];
  #moments: Moment[] = [];
  #pieces: Piece[] = [];
  #length = 0;
  #nextChunk = 0;
  #nextPiece = 0;
  /** The editor that is open right now. */
  #open: Pick<Piece, 'number' | 'questionId' | 'languageId'> | null = null;
  /** Added to the time of this computer, it gives the time of the server. */
  #clockOffsetMs = 0;
  #last = 0;
  #isFront: boolean | null = null;
  #isSending = false;
  /** True after the api refused something for good. Nothing more is noted then. */
  #isOver = false;
  #copied: string[] = [];
  #timer: ReturnType<typeof setInterval> | undefined;

  constructor(options: Options) {
    this.#options = options;
  }

  /** Every answer of the server compares the two clocks again. */
  setClock(offsetMs: number): void {
    this.#clockOffsetMs = offsetMs;
  }

  /** Begins to listen. */
  start(): void {
    this.#timer = setInterval(() => void this.flush(), SEND_EVERY_MS);
    document.addEventListener('copy', this.#onCopy);
    document.addEventListener('cut', this.#onCopy);
    window.addEventListener('pagehide', this.#onLeaving);
    if (this.#options.events) {
      document.addEventListener('visibilitychange', this.#look);
      window.addEventListener('focus', this.#look);
      window.addEventListener('blur', this.#look);
      this.#look();
    }
  }

  /** Stops to listen, and sends the rest. */
  stop(): void {
    clearInterval(this.#timer);
    document.removeEventListener('copy', this.#onCopy);
    document.removeEventListener('cut', this.#onCopy);
    window.removeEventListener('pagehide', this.#onLeaving);
    document.removeEventListener('visibilitychange', this.#look);
    window.removeEventListener('focus', this.#look);
    window.removeEventListener('blur', this.#look);
    void this.flush();
  }

  /** An editor opened with this text. */
  open(questionId: string, languageId: string, text: string): void {
    this.#open = { number: this.#nextPiece++, questionId, languageId };
    if (this.#options.writing && !this.#isOver) {
      const [first, ...rest] = partsOf(text);
      const at = this.#now();
      this.#pieces.push({ ...this.#open, start: { at, text: first! }, edits: [] });
      this.#length += first!.length;
      let from = first!.length;
      for (const part of rest) {
        this.#addEdit({ at, from, removed: 0, text: part, paste: 'Own' });
        from += part.length;
      }
    }
  }

  /**
   * The text in the open editor changed.
   * @param splices The changes, each one after the last one is done.
   * @param how Typed by a person, pasted by a person, or put there by the page itself.
   * @param before The text before, to recognise code that only moves. Asked for only after a paste.
   */
  change(splices: readonly Splice[], how: 'typed' | 'pasted' | 'page', before: () => string): void {
    if (!this.#open || this.#isOver) {
      return;
    }
    const at = this.#now();
    let origin: Origin | undefined;
    if (how === 'page') {
      origin = 'Own';
    } else if (how === 'pasted') {
      // Several cursors get the same text, or one line of it each. Together they are one paste.
      const text = splices.map((splice) => splice.text).join('\n');
      const isOwn = this.#isKnown(text) || splices.every((splice) => this.#isKnown(splice.text, before));
      origin = isOwn ? 'Own' : 'Elsewhere';
      if (this.#options.events) {
        const pasted = { questionId: this.#open.questionId, length: text.length, lines: text.split('\n').length, isOwn };
        this.#moments.push({ kind: 'Pasted', at, pasted });
      }
    }
    if (this.#options.writing) {
      for (const { from, removed, text } of splices) {
        const paste = origin && text !== '' ? { paste: origin } : {};
        let place = from;
        for (const [index, part] of partsOf(text).entries()) {
          this.#addEdit({ at, from: place, removed: index === 0 ? removed : 0, text: part, ...paste });
          place += part.length;
        }
      }
    }
  }

  /** Sends what there is. What does not arrive is sent again the next time. */
  async flush(): Promise<void> {
    // While something waits, the next chunk goes on growing. So an hour without a network is a few chunks and not hundreds.
    if (this.#waiting.length === 0) {
      this.#close();
    }
    if (this.#isSending) {
      return;
    }
    this.#isSending = true;
    try {
      while (this.#waiting.length > 0) {
        await this.#options.send(this.#waiting[0]!, false);
        this.#waiting.shift();
      }
    } catch (error) {
      this.#failed(error);
    } finally {
      this.#isSending = false;
    }
  }

  /** The page goes away, so everything has to go now. A chunk that arrives twice is kept once. */
  readonly #onLeaving = () => {
    this.#close();
    for (const chunk of this.#waiting) {
      this.#options.send(chunk, true).catch((error: unknown) => this.#failed(error));
    }
  };

  readonly #onCopy = (event: ClipboardEvent) => {
    // The editor fills the clipboard itself. Anywhere else on the page, the selection says what goes in.
    const text = event.clipboardData?.getData('text/plain') || (document.getSelection()?.toString() ?? '');
    if (text.trim() !== '') {
      this.#copied = [plain(text), ...this.#copied].slice(0, MAX_COPIED);
    }
  };

  /** Notes when the page comes to the front or goes away from it. */
  readonly #look = () => {
    const isFront = document.visibilityState === 'visible' && document.hasFocus();
    if (isFront !== this.#isFront && !this.#isOver) {
      this.#isFront = isFront;
      this.#moments.push({ kind: isFront ? 'Back' : 'Left', at: this.#now() });
      if (!isFront) {
        // A phone can end a page in the background without another word.
        void this.flush();
      }
    }
  };

  #isKnown(text: string, before?: () => string): boolean {
    const wanted = plain(text);
    return this.#copied.includes(wanted) || (before !== undefined && before().includes(wanted));
  }

  #addEdit(edit: Edit): void {
    let piece = this.#pieces.at(-1);
    if (piece?.number !== this.#open!.number) {
      // An earlier chunk has the beginning of it.
      piece = { ...this.#open!, edits: [] };
      this.#pieces.push(piece);
    }
    if (!joinEdits(piece.edits.at(-1), edit)) {
      piece.edits.push(edit);
    }
    this.#length += edit.text.length;
    if (this.#length > MAX_LENGTH || this.#pieces.reduce((sum, { edits }) => sum + edits.length, 0) >= MAX_EDITS) {
      this.#close();
    }
  }

  /** Turns everything that was noted into a chunk with a number of its own. From here on it never changes. */
  #close(): void {
    if (this.#isOver || (this.#moments.length === 0 && this.#pieces.length === 0)) {
      return;
    }
    this.#waiting.push({
      session: this.#session,
      number: this.#nextChunk++,
      moments: this.#moments,
      pieces: this.#pieces,
    });
    this.#moments = [];
    this.#pieces = [];
    this.#length = 0;
  }

  #failed(error: unknown): void {
    // The api understood it and does not want it: the attempt is over, or its space is full.
    if (error instanceof ApiError && error.status >= 400 && error.status < 500 && ![401, 408, 429].includes(error.status)) {
      this.#isOver = true;
      this.#waiting = [];
      this.#moments = [];
      this.#pieces = [];
    }
  }

  /** The clock of the computer can be set back. The order of the changes must not suffer from it. */
  #now(): number {
    const now = Math.round(Date.now() + this.#clockOffsetMs - this.#options.startedAt);
    this.#last = Math.min(DAY_MS, Math.max(this.#last, now));
    return this.#last;
  }
}

/** A text without what a clipboard changes on its way. */
const plain = (text: string) => text.replace(/\r\n?/g, '\n').trim();
