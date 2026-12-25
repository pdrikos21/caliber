import { useId, useRef, useState } from 'react';

import { Button } from './Button';

interface Props {
  label: string;
  value: string;
}

/** A text that has to be taken somewhere else, such as a link. */
export function CopyField({ label, value }: Props) {
  const id = useId();
  const field = useRef<HTMLInputElement>(null);
  const [note, setNote] = useState('');

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value);
      setNote('Copied.');
    } catch {
      // The browser may refuse, for example without https. Then the person copies by hand.
      field.current?.select();
      setNote('Your browser does not allow it. The text is selected, so press Ctrl+C.');
    }
  };

  return (
    <div>
      <label htmlFor={id} className="font-semibold wrap-anywhere">
        {label}
      </label>
      <div className="mt-1 flex gap-2">
        <input
          id={id}
          ref={field}
          readOnly
          value={value}
          onFocus={(event) => event.target.select()}
          className="w-full min-w-0 rounded-panel border border-muted bg-surface px-3 py-2 font-mono text-sm"
        />
        <Button look="quiet" onClick={() => void copy()}>
          Copy
        </Button>
      </div>
      <p role="status" className="mt-1 text-sm text-muted">
        {note}
      </p>
    </div>
  );
}
