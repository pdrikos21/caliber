import { useEffect, useMemo, useState } from 'react';

export type Loaded<T> = { status: 'loading' } | { status: 'failed'; message: string } | { status: 'ready'; data: T };

/**
 * Loads the data of a page, and again whenever the function changes.
 * @param load Has to be stable (useCallback), otherwise it would load forever.
 */
export function useLoad<T>(load: () => Promise<T>): [Loaded<T>, reload: () => void] {
  const [round, setRound] = useState(0);
  // Every round is a question of its own, and an answer remembers which one it belongs to.
  const question = useMemo(() => ({ load, round }), [load, round]);
  const [answer, setAnswer] = useState<{ question: object; result: Loaded<T> } | null>(null);

  useEffect(() => {
    // A slow answer to an old question must not replace the answer to a newer one.
    let isCurrent = true;
    const keep = (result: Loaded<T>) => {
      if (isCurrent) {
        setAnswer({ question, result });
      }
    };
    question.load().then(
      (data) => keep({ status: 'ready', data }),
      (error: unknown) => keep({ status: 'failed', message: messageOf(error) }),
    );
    return () => {
      isCurrent = false;
    };
  }, [question]);

  const current: Loaded<T> = answer?.question === question ? answer.result : { status: 'loading' };
  return [current, () => setRound((last) => last + 1)];
}

/** The text for a person. Anything that is not from the api is a mistake of ours. */
export const messageOf = (error: unknown): string =>
  error instanceof Error && error.name === 'ApiError' ? error.message : 'Something went wrong in this page. Reload it.';
