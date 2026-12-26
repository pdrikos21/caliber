/** Rows of a query: how an author writes them, and how the sandbox prints them. */
import type { Output } from '../api/types';

export type Cell = string | number | null;

export interface RowSet {
  /** The names of the columns, or null for expected rows. They never count. */
  columns: string[] | null;
  rows: Cell[][];
  /** True when there were more rows than these. */
  isCut: boolean;
}

/** Limits of the api, which checks them again. */
const MAX_ROWS = 10_000;
const MAX_CELLS = 64;

const isCell = (value: unknown): value is Cell =>
  value === null || typeof value === 'string' || typeof value === 'number';

const isRow = (value: unknown): value is Cell[] =>
  Array.isArray(value) && value.length >= 1 && value.length <= MAX_CELLS && value.every(isCell);

const read = (text: string): unknown => {
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
};

/** The rows that an author expects, or null while the text is something else. */
export function expectedRows(text: string): RowSet | null {
  const rows = read(text);
  return Array.isArray(rows) && rows.length <= MAX_ROWS && rows.every(isRow) ? { columns: null, rows, isCut: false } : null;
}

/** What the sandbox printed: the names of the columns, then a row per line. Null when no query ran. */
export function printedRows({ text, isCut }: Output): RowSet | null {
  const lines = text.split('\n').filter(Boolean);
  if (isCut) {
    // The report keeps only the beginning, so the last line is rarely complete.
    lines.pop();
  }
  const [columns, ...rows] = lines.map(read);
  return isRow(columns) && rows.every(isRow) ? { columns: columns.map(String), rows, isCut } : null;
}
