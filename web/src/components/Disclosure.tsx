import type { ReactNode } from 'react';

interface Props {
  /** Unique on the page. */
  id: string;
  isOpen: boolean;
  onToggle: () => void;
  /** The line that is always there. */
  summary: ReactNode;
  /** Only drawn while it is open, so nothing is loaded for a closed one. */
  children: ReactNode;
}

/** One row of a list that opens to show more. */
export function Disclosure({ id, isOpen, onToggle, summary, children }: Props) {
  return (
    <li className={`border-b border-line ${isOpen ? 'bg-surface' : ''}`}>
      <button
        type="button"
        aria-expanded={isOpen}
        aria-controls={id}
        onClick={onToggle}
        className="flex w-full flex-wrap items-center gap-x-6 gap-y-1 px-3 py-3 text-left hover:bg-raised"
      >
        {summary}
      </button>
      <div id={id} hidden={!isOpen} className="px-3 pb-6">
        {isOpen && children}
      </div>
    </li>
  );
}
