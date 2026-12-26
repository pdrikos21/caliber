import type { ProblemKind } from '../api/types';
import { expectedRows } from '../domain/rows';
import { RowTable } from './RowTable';
import { Sample } from './Sample';

interface Props {
  kind: ProblemKind;
  /** For example "Expected". The word for the answer follows. */
  prefix: string;
  /** Number of the test, when the page shows several without a title. */
  number?: number;
  text: string;
}

/** What a test expects: the output of a program, or the rows of a query. */
export function ExpectedAnswer({ kind, prefix, number, text }: Props) {
  const rows = kind === 'Sql' ? expectedRows(text) : null;
  const label = `${prefix} ${kind === 'Sql' ? 'rows' : 'output'}${number === undefined ? '' : ` ${number}`}`;
  return rows ? <RowTable label={label} result={rows} /> : <Sample label={label} text={text} />;
}
