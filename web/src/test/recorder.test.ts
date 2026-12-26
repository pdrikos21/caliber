/** The recorder alone: what it notes, what it leaves out, and what happens without a network. */
import { afterEach, beforeEach, expect, test, vi } from 'vitest';

import { partsOf, type Chunk, type Edit } from '../activity/chunk';
import { Recorder, type Announced } from '../activity/recorder';
import { ApiError, unreachable } from '../api/errors';

const START = Date.parse('2027-01-01T10:00:00Z');
const BOTH: Announced = { events: true, writing: true };
let isFront = true;
let recorder: Recorder;

beforeEach(() => {
  isFront = true;
  vi.useFakeTimers({ now: START });
  vi.spyOn(document, 'hasFocus').mockImplementation(() => isFront);
});
afterEach(() => {
  recorder.stop();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

/** Starts a recorder. Its chunks go to the function, which can also refuse them. */
function record(announced: Announced, answer: (chunk: Chunk) => void = () => undefined) {
  const arrived: Chunk[] = [];
  const urgent: Chunk[] = [];
  recorder = new Recorder({
    ...announced,
    startedAt: START,
    send: async (chunk, isUrgent) => {
      answer(chunk);
      (isUrgent ? urgent : arrived).push(structuredClone(chunk));
    },
  });
  recorder.start();
  return { arrived, urgent };
}
const type = (from: number, text: string, removed = 0) => recorder.change([{ from, removed, text }], 'typed', () => '');
const paste = (text: string, before = '') => recorder.change([{ from: 0, removed: 0, text }], 'pasted', () => before);
const pass = (ms: number) => vi.advanceTimersByTimeAsync(ms);
function turn(toFront: boolean) {
  isFront = toFront;
  window.dispatchEvent(new Event(toFront ? 'focus' : 'blur'));
}
const editsOf = (chunks: Chunk[]) => chunks.flatMap(({ pieces }) => pieces.flatMap(({ edits }) => edits));

/** Does what the player of the recruiter will do. */
const replay = (start: string, edits: Edit[]) =>
  edits.reduce((text, { from, removed, text: added }) => text.slice(0, from) + added + text.slice(from + removed), start);

test('quick keys become one change, and nothing of the text is lost', async () => {
  const { arrived } = record(BOTH);
  recorder.open('q1', 'l1', 'int ');
  for (const [index, letter] of [...'main'].entries()) {
    type(4 + index, letter);
    await pass(60);
  }
  await pass(1000);
  type(7, '', 1);
  await pass(50);
  type(6, '', 1);
  // Somewhere else in the text, so it stands for itself.
  type(0, '// ');
  await pass(10_000);

  expect(arrived).toHaveLength(1);
  const [piece] = arrived[0]!.pieces;
  expect(piece).toMatchObject({ number: 0, questionId: 'q1', languageId: 'l1', start: { at: 0, text: 'int ' } });
  expect(piece!.edits).toEqual([
    { at: 0, from: 4, removed: 0, text: 'main' },
    { at: 1240, from: 6, removed: 2, text: '' },
    { at: 1290, from: 0, removed: 0, text: '// ' },
  ]);
  expect(replay('int ', piece!.edits)).toBe('// int ma');
});

test('a paste from outside is told from code that only moves', async () => {
  const { arrived } = record(BOTH);
  recorder.open('q1', 'l1', '');
  paste('one\ntwo');
  // It stands in the editor already.
  paste('one', 'one\ntwo');
  // Copied from the page, for example out of an example of the question.
  const copy = new Event('copy');
  Object.assign(copy, { clipboardData: { getData: () => 'from\r\nthe page' } });
  document.dispatchEvent(copy);
  paste('from\nthe page');
  await pass(10_000);

  const pasted = arrived[0]!.moments.flatMap((moment) => (moment.kind === 'Pasted' ? [moment.pasted] : []));
  expect(pasted).toEqual([
    { questionId: 'q1', length: 7, lines: 2, isOwn: false },
    { questionId: 'q1', length: 3, lines: 1, isOwn: true },
    { questionId: 'q1', length: 13, lines: 2, isOwn: true },
  ]);
  expect(editsOf(arrived).map((edit) => edit.paste)).toEqual(['Elsewhere', 'Own', 'Own']);
});

test('only what was announced is noted', async () => {
  const events = record({ events: true, writing: false }).arrived;
  recorder.open('q1', 'l1', 'given code');
  type(0, 'typed');
  paste('secret text');
  await pass(10_000);
  expect(events).toHaveLength(1);
  expect(events[0]!.pieces).toEqual([]);
  expect(JSON.stringify(events)).not.toMatch(/given|typed|secret/);
  recorder.stop();

  const writing = record({ events: false, writing: true }).arrived;
  recorder.open('q1', 'l1', '');
  paste('text');
  turn(false);
  await pass(10_000);
  expect(writing[0]!.moments).toEqual([]);
  expect(editsOf(writing)).toHaveLength(1);
});

test('leaving is sent at once, and coming back is noted once', async () => {
  const { arrived } = record({ events: true, writing: false });
  await pass(4000);
  turn(false);
  // The browser reports the same thing in two ways.
  document.dispatchEvent(new Event('visibilitychange'));
  await pass(0);
  expect(arrived.flatMap(({ moments }) => moments)).toEqual([
    { kind: 'Back', at: 0 },
    { kind: 'Left', at: 4000 },
  ]);
  await pass(3000);
  turn(true);
  await pass(10_000);
  expect(arrived.at(-1)!.moments).toEqual([{ kind: 'Back', at: 7000 }]);
});

test('without a network everything waits, and arrives in order afterwards', async () => {
  let failure: ApiError | null = unreachable();
  const tried: number[] = [];
  const { arrived } = record(BOTH, ({ number }) => {
    tried.push(number);
    if (failure) {
      throw failure;
    }
  });
  recorder.open('q1', 'l1', '');
  let text = '';
  for (let index = 0; index < 12; index++) {
    type(text.length, `line ${index}\n`);
    text += `line ${index}\n`;
    await pass(5000);
    failure = [unreachable(), new ApiError('Busy', 429), new ApiError('Away', 503, 'activity.unavailable')][index % 3]!;
  }
  expect(arrived).toEqual([]);
  // One chunk after the other, or the api would have to wait for the first one.
  expect(new Set(tried)).toEqual(new Set([0]));

  failure = null;
  await pass(20_000);
  expect(arrived.map(({ number }) => number)).toEqual([0, 1]);
  expect(new Set(arrived.map(({ session }) => session)).size).toBe(1);
  // The second chunk goes on with the same piece, and does not say its beginning again.
  expect(arrived[1]!.pieces[0]).toMatchObject({ number: 0 });
  expect(arrived[1]!.pieces[0]!.start).toBeUndefined();
  expect(replay('', editsOf(arrived))).toBe(text);
});

test('after a refusal for good, nothing more is noted', async () => {
  const tried: Chunk[] = [];
  record(BOTH, (chunk) => {
    tried.push(chunk);
    throw new ApiError('No more space.', 422, 'activity.full');
  });
  recorder.open('q1', 'l1', '');
  await pass(10_000);
  type(0, 'more');
  turn(false);
  await pass(60_000);
  expect(tried).toHaveLength(1);
});

test('a page that closes sends the rest, and the same chunk again when it stays after all', async () => {
  const { arrived, urgent } = record(BOTH);
  recorder.open('q1', 'l1', 'x');
  window.dispatchEvent(new Event('pagehide'));
  await pass(10_000);
  expect(urgent).toHaveLength(1);
  // The api keeps the same number only once.
  expect(arrived).toEqual(urgent);
});

test('a text that is too long for one change is cut, but never inside a character', async () => {
  const long = `${'a'.repeat(59_999)}\u{1F600}${'b'.repeat(70_000)}`;
  const parts = partsOf(long);
  expect(parts.map((part) => part.length)).toEqual([59_999, 60_000, 10_002]);
  expect(parts.join('')).toBe(long);

  const { arrived } = record({ events: false, writing: true });
  recorder.open('q1', 'l1', 'old');
  recorder.change([{ from: 0, removed: 3, text: long }], 'pasted', () => 'old');
  await pass(10_000);
  expect(replay('old', editsOf(arrived))).toBe(long);
});

test('a clock that is set back or far ahead spoils nothing', async () => {
  const { arrived } = record(BOTH);
  recorder.setClock(5000);
  recorder.open('q1', 'l1', '');
  type(0, 'a');
  recorder.setClock(-60_000);
  await pass(1000);
  type(9, 'b');
  recorder.setClock(1e12);
  type(3, 'c');
  await pass(10_000);
  expect(editsOf(arrived).map(({ at }) => at)).toEqual([5000, 5000, 86_400_000]);
});
