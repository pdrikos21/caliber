/** Reading rows, as an author writes them and as the sandbox prints them. */
import { expect, test } from 'vitest';

import { expectedRows, printedRows } from '../domain/rows';

test('expected rows follow the rules of the api', () => {
  expect(expectedRows('[["Ada", 3.5], [null, -1]]')?.rows).toEqual([['Ada', 3.5], [null, -1]]);
  expect(expectedRows('[]')?.rows).toEqual([]);
  for (const text of ['', '[', '{}', '"x"', '[1]', '[[]]', '[[true]]', '[[["x"]]]']) {
    expect(expectedRows(text), text).toBeNull();
  }
});

test('printed rows start with the names of the columns', () => {
  expect(printedRows({ text: '["n"]\n[1]\n[2]\n', isCut: false })).toEqual({ columns: ['n'], rows: [[1], [2]], isCut: false });
  expect(printedRows({ text: '["n"]\n', isCut: false })?.rows).toEqual([]);
  // The report stops in the middle of a row.
  expect(printedRows({ text: '["n"]\n[1]\n[2', isCut: true })).toEqual({ columns: ['n'], rows: [[1]], isCut: true });
  expect(printedRows({ text: '', isCut: false })).toBeNull();
  expect(printedRows({ text: 'hello\n', isCut: false })).toBeNull();
});
