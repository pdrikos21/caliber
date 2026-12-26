import { useId } from 'react';

import type { Cell, RowSet } from '../domain/rows';

/** A page with thousands of rows would only be slow. Nobody reads them all. */
const SHOWN_ROWS = 100;

/** The rows of a query as a table. */
export function RowTable({ label, result }: { label: string; result: RowSet }) {
  const labelId = useId();
  const { columns, rows, isCut } = result;
  const shown = rows.slice(0, SHOWN_ROWS);
  return (
    <div className="min-w-0">
      <p id={labelId} className="text-sm text-muted">
        {label}
      </p>
      {rows.length === 0 && !columns ? (
        <p className="mt-1 rounded-panel border border-line bg-surface p-3 text-sm">No rows.</p>
      ) : (
        <div className="mt-1 max-h-60 overflow-auto rounded-panel border border-line bg-surface">
          <table aria-labelledby={labelId} className="w-full text-left font-mono text-sm">
            {columns && (
              <thead className="text-muted">
                <tr className="border-b border-muted">
                  {columns.map((name, index) => (
                    // Two columns can have the same name, and their order never changes. The rows are the same.
                    <th key={index} className="px-3 py-1.5 font-normal">
                      {name}
                    </th>
                  ))}
                </tr>
              </thead>
            )}
            <tbody>
              {shown.map((row, index) => (
                <tr key={index} className="border-b border-line last:border-b-0">
                  {row.map((cell, place) => (
                    <td key={place} className="px-3 py-1.5 whitespace-pre-wrap">
                      <CellText cell={cell} />
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {rows.length === 0 && columns && <p className="mt-1 text-sm text-muted">No rows.</p>}
      {(isCut || shown.length < rows.length) && (
        <p className="mt-1 text-sm text-muted">Only the first {shown.length} rows.</p>
      )}
    </div>
  );
}

/** NULL and an empty text look different, because they are different answers. */
function CellText({ cell }: { cell: Cell }) {
  if (cell === null) {
    return <span className="text-muted">NULL</span>;
  }
  return cell === '' ? <span className="text-muted">(empty text)</span> : String(cell);
}
