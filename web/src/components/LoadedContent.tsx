import type { ReactNode } from 'react';

import type { Loaded } from '../hooks/useLoad';
import { Button } from './Button';
import { Problem } from './Notice';

interface Props<T> {
  content: Loaded<T>;
  reload: () => void;
  /** Draws the data once it is here. */
  children: (data: T) => ReactNode;
}

/** The three states of every page that loads something: waiting, failed, ready. */
export function LoadedContent<T>({ content, reload, children }: Props<T>) {
  switch (content.status) {
    case 'loading':
      return <p className="mt-8 text-muted">Loading.</p>;
    case 'failed':
      return (
        <div className="mt-8 grid justify-items-start gap-4">
          <Problem>{content.message}</Problem>
          <Button look="quiet" onClick={reload}>
            Try again
          </Button>
        </div>
      );
    case 'ready':
      return children(content.data);
  }
}
