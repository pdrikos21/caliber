import { useEffect, useRef, useState, type ReactNode } from 'react';

import { useSubmit } from '../hooks/useSubmit';
import { Button } from './Button';
import { Problem } from './Notice';

interface Props {
  /** The button that is always there. */
  action: string;
  /** The button that really does it. */
  confirm: string;
  look?: 'main' | 'quiet';
  /** What happens, in one or two sentences. Appears together with the second button. */
  children: ReactNode;
  onConfirm: () => Promise<void>;
  /** Shows the latest state. Offered when a colleague changed something in the meantime. */
  onReload: () => void;
}

/** An action that cannot be undone, or that hits many people, takes two clicks on two different buttons. */
export function ConfirmAction({ look = 'main', ...rest }: Props) {
  const [isAsking, setAsking] = useState(false);
  return isAsking ? (
    <Question {...rest} onCancel={() => setAsking(false)} />
  ) : (
    <Button look={look} onClick={() => setAsking(true)}>
      {rest.action}
    </Button>
  );
}

function Question({ action, confirm, children, onConfirm, onReload, onCancel }: Omit<Props, 'look'> & { onCancel: () => void }) {
  const [submission, run] = useSubmit();
  const box = useRef<HTMLDivElement>(null);
  // The first button is gone now, so the keyboard and a screen reader continue here.
  useEffect(() => box.current?.focus(), []);
  return (
    <div
      ref={box}
      role="group"
      aria-label={action}
      tabIndex={-1}
      className="max-w-[70ch] border-l-4 border-limit bg-surface px-4 py-3"
    >
      <p>{children}</p>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-4 flex flex-wrap gap-3">
        {submission.code === 'conflict' ? (
          <Button onClick={onReload}>Show the latest state</Button>
        ) : (
          <Button disabled={submission.isPending} onClick={() => void run(onConfirm)}>
            {confirm}
          </Button>
        )}
        <Button look="quiet" onClick={onCancel}>
          Not now
        </Button>
      </div>
    </div>
  );
}
