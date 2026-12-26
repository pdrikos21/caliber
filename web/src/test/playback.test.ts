/** Putting a recording back together, also a strange one: any browser can send anything. */
import { expect, test } from 'vitest';

import type { WrittenEdit, WrittenPiece } from '../api/types';
import { formatSpan } from '../domain/format';
import { Playback, type Frame } from '../domain/playback';
import { gapOf, happeningsOf, readable, summaryOf } from '../domain/recording';

const FOREIGN = 'def total(numbers):\n    return sum(numbers)';
const edit = (at: number, from: number, removed: number, text: string, paste: WrittenEdit['paste'] = null): WrittenEdit => ({
  at,
  from,
  removed,
  text,
  paste,
});
const piece = (at: number, text: string, edits: WrittenEdit[], languageKey = 'python'): WrittenPiece => ({
  languageKey,
  language: languageKey,
  at,
  text,
  edits,
  isBroken: false,
});
const lastOf = (playback: Playback) => playback.frameAfter(playback.stepsAt(playback.end));
/** The marked parts as texts, for example "Own: x". */
const marked = ({ text, spans }: Frame) =>
  spans.toSorted((first, second) => first.from - second.from).map(({ from, to, origin }) => `${origin}: ${text.slice(from, to)}`);

test('the text is right at every moment, forwards and backwards', () => {
  const playback = new Playback([
    piece(1000, 'given', [edit(2000, 5, 0, ' code'), edit(5000, 0, 6, ''), edit(5000, 4, 0, '!')]),
    // Only looked at, so nobody wants to see it.
    piece(6000, '', [], 'java'),
    piece(8000, '', [edit(9000, 0, 0, 'x')], 'cpp'),
  ]);
  const textAt = (moment: number) => playback.frameAfter(playback.stepsAt(moment)).text;
  expect([1000, 1999, 2000, 4999, 5000, 7000, 8500, 9000].map(textAt)).toEqual([
    'given', 'given', 'given code', 'given code', 'code!', 'code!', '', 'x',
  ]);
  expect(textAt(2000)).toBe('given code');
  expect([playback.start, playback.end, lastOf(playback).languageKey]).toEqual([1000, 9000, 'cpp']);
});

test('a long recording jumps to any moment', () => {
  const edits = Array.from({ length: 2000 }, (_, index) => edit(index, index, 0, String(index % 10)));
  const playback = new Playback([piece(0, '', edits)]);
  expect(lastOf(playback).text).toHaveLength(2000);
  expect(playback.frameAfter(playback.stepsAt(766)).text).toBe('0123456789'.repeat(76) + '0123456');
  expect(playback.frameAfter(1).text).toBe('');
});

test('marks stay with the pasted text while somebody writes around and inside it', () => {
  const start = edit(1, 0, 0, FOREIGN, 'Elsewhere');
  const frame = lastOf(new Playback([piece(0, '', [start, edit(2, 0, 0, '# mine\n'), edit(3, 7 + 4, 5, 'mean'), edit(4, 0, 2, '')])]));
  expect(frame.text).toBe('mine\ndef mean(numbers):\n    return sum(numbers)');
  expect(marked(frame)).toEqual(['Elsewhere: def ', 'Elsewhere: (numbers):\n    return sum(numbers)']);
  // Deleting it takes the mark away as well.
  expect(marked(lastOf(new Playback([piece(0, '', [start, edit(2, 0, 999, '')])])))).toEqual([]);
});

test('a text from elsewhere stays one when it is moved, reloaded or comes back', () => {
  const moved = new Playback([
    piece(0, '', [edit(1, 0, 0, `${FOREIGN}\n`, 'Elsewhere'), edit(2, 0, 99, ''), edit(3, 0, 0, FOREIGN, 'Own')]),
  ]);
  expect(marked(lastOf(moved))).toEqual([`Elsewhere: ${FOREIGN}`]);
  expect(moved.pastes).toEqual([1]);

  const back = [edit(1, 0, 0, FOREIGN, 'Elsewhere'), edit(2, 0, 99, `a = 1\n${FOREIGN}\nb = 2`, 'Own')];
  expect(marked(lastOf(new Playback([piece(0, '', back)])))).toEqual(['Own: a = 1\n', `Elsewhere: ${FOREIGN}`, 'Own: \nb = 2']);

  const reloaded = [piece(0, '', [edit(1, 0, 0, FOREIGN, 'Elsewhere')]), piece(5, FOREIGN, [edit(6, 0, 0, 'x')])];
  expect(marked(lastOf(new Playback(reloaded)))).toEqual([`Elsewhere: ${FOREIGN}`]);
  // A few letters can be the same by chance, and nobody should be blamed for that.
  const short = [edit(1, 0, 0, 'return x', 'Elsewhere'), edit(2, 0, 9, ''), edit(3, 0, 0, 'x', 'Own')];
  expect(marked(lastOf(new Playback([piece(0, '', short)])))).toEqual(['Own: x']);
});

test('a strange recording breaks nothing', () => {
  const strange = [edit(500, 900, 900, 'a'), edit(100, 0, 0, 'b', 'Elsewhere'), edit(100, 1, 99, '', 'Own')];
  const playback = new Playback([piece(300, '', strange), piece(200, '', [edit(200, 0, 0, 'c')])]);
  // Time never goes back.
  expect([playback.start, playback.end, playback.pastes]).toEqual([300, 500, [500]]);
  expect(playback.frameAfter(4)).toMatchObject({ text: 'b', spans: [{ from: 0, to: 1 }], caret: 1 });
  expect(lastOf(playback).text).toBe('c');
  expect(new Playback([]).isEmpty).toBe(true);
  expect(new Playback([]).frameAfter(0).text).toBe('');
});

test('long pauses are shortened, but only when that is wanted', () => {
  const playback = new Playback([piece(0, '', [edit(1000, 0, 0, 'a'), edit(60_000, 1, 0, 'b'), edit(61_000, 2, 0, 'c')])]);
  expect(playback.advance(1000, 500, true)).toBe(1500);
  expect(playback.advance(2900, 200, true)).toBe(60_000);
  expect(playback.advance(2900, 200, false)).toBe(3100);
  // A shorter pause is played as it was.
  expect(playback.advance(60_500, 100, true)).toBe(60_600);
  expect(playback.advance(60_500, 9999, false)).toBe(61_000);
});

test('the events are told in words', () => {
  const pasted = { questionId: 'q1', length: 340, lines: 12, isOwn: false };
  const events = {
    state: 'Available' as const,
    away: [{ from: 252_000, to: 327_000 }],
    pastes: [{ ...pasted, at: 331_000 }, { ...pasted, at: 100, isOwn: true, length: 1, lines: 1 }],
  };
  expect(happeningsOf(events).map(({ at, text }) => `${at} ${text}`)).toEqual([
    '100 Pasted 1 character in 1 line, copied inside the assessment',
    '252000 Away for 1 min 15 s',
    '331000 Pasted 340 characters in 12 lines, copied elsewhere',
  ]);
  expect(summaryOf(events)).toBe(
    'Away from the page 1 time, 1 min 15 s altogether. 1 paste from elsewhere, 340 characters altogether.',
  );
  expect(summaryOf({ ...events, away: [], pastes: [] })).toBe(
    'The page stayed in front the whole time. Nothing was pasted from elsewhere.',
  );
  expect([gapOf('Available'), gapOf('Cut'), gapOf('Available', true)].map((gap) => gap?.slice(0, 9))).toEqual([
    undefined, 'There was', 'A part of',
  ]);
  expect(() => readable({ state: 'Unavailable' })).toThrow('cannot be read');
  expect([400, 59_600, 60_000, 3_599_000, 7_500_000].map(formatSpan)).toEqual(['0 s', '1 min', '1 min', '59 min 59 s', '2 h 5 min']);
});
