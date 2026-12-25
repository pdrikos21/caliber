import { useState } from 'react';

import { ApiError } from '../api/errors';
import { messageOf } from './useLoad';

export interface Submission {
  isPending: boolean;
  /** The message for the whole form, or null. */
  problem: string | null;
  /** Our own code of the problem, for pages that offer a way out of it. */
  code: string;
  /** Messages per field. */
  fields: Readonly<Record<string, string>>;
}

const READY: Submission = { isPending: false, problem: null, code: '', fields: {} };

/** Runs an action of the person, blocks a second click meanwhile, and keeps what went wrong. */
export function useSubmit(): [Submission, run: (action: () => Promise<void>) => Promise<void>] {
  const [submission, setSubmission] = useState(READY);

  const run = async (action: () => Promise<void>) => {
    if (submission.isPending) {
      return;
    }
    setSubmission({ ...READY, isPending: true });
    try {
      await action();
      setSubmission(READY);
    } catch (error) {
      const { code, fields } = error instanceof ApiError ? error : READY;
      setSubmission({ isPending: false, problem: messageOf(error), code, fields });
    }
  };

  return [submission, run];
}
