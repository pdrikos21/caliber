import type { Output, ProblemKind, Report } from '../api/types';
import { printedRows } from '../domain/rows';
import { ExpectedAnswer } from './ExpectedAnswer';
import { RowTable } from './RowTable';
import { Sample } from './Sample';

interface Props {
  kind: ProblemKind;
  position: number;
  /** Only where the reader does not see it anyway. */
  input?: string;
  expected: string;
  printed: Report['tests'][number];
  /** True for the person who wrote it. */
  isOwn: boolean;
}

/** One test that did not pass: what was expected, and what the program or the query answered. */
export function TestOutput({ kind, position, input, expected, printed, isOwn }: Props) {
  const { stdout, stderr, exitCode } = printed;
  const isSql = kind === 'Sql';
  // A query that failed has no rows, or only the first ones.
  const rows = isSql && exitCode === 0 ? printedRows(stdout) : null;
  const label = `${isOwn ? 'Your' : "The candidate's"} ${isSql ? 'rows' : 'output'}`;
  return (
    <section aria-label={`Test ${position}`} className="mt-6 grid gap-4 sm:grid-cols-2">
      {input !== undefined && (
        <div className="min-w-0 sm:col-span-2">
          <Sample label={`Test ${position}, ${isSql ? 'script for the tables' : 'input'}`} text={input} />
        </div>
      )}
      <ExpectedAnswer kind={kind} prefix={`Test ${position}, expected`} text={expected} />
      {rows ? (
        <RowTable label={label} result={rows} />
      ) : (
        <Sample label={labelOf(label, stdout)} text={stdout.text || '(nothing)'} />
      )}
      {stderr.text && (
        <div className="min-w-0 sm:col-span-2">
          <Sample
            label={labelOf(isSql ? 'Message of the database' : `Error output, exit code ${exitCode ?? 'unknown'}`, stderr)}
            text={stderr.text}
          />
        </div>
      )}
    </section>
  );
}

/** A label that says when the text is not complete. */
export const labelOf = (name: string, { isCut }: Output) => (isCut ? `${name}, only the beginning` : name);
