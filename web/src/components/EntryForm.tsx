import type { ReactNode } from 'react';

import type { Submission } from '../hooks/useSubmit';
import { Button } from './Button';
import { Problem } from './Notice';

interface Props {
  submission: Submission;
  /** What the button says, for example "Sign in". */
  action: string;
  /** Receives the values of the fields by their names. */
  onSubmit: (values: Record<string, string>) => void;
  /** The fields. */
  children: ReactNode;
}

/** The frame of a short form: the fields, what went wrong, and one button. */
export function EntryForm({ submission, action, onSubmit, children }: Props) {
  return (
    <form
      className="mt-8 grid gap-4"
      onSubmit={(event) => {
        event.preventDefault();
        const values = [...new FormData(event.currentTarget)].filter(([, value]) => typeof value === 'string');
        onSubmit(Object.fromEntries(values) as Record<string, string>);
      }}
    >
      {children}
      {submission.problem && <Problem>{submission.problem}</Problem>}
      <Button type="submit" disabled={submission.isPending}>
        {action}
      </Button>
    </form>
  );
}
