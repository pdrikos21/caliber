import { useCallback, useEffect, useState } from 'react';

import type { Attempt } from '../api/types';
import { withClock, type TimedAttempt } from '../domain/time';
import { useSession } from '../session/session';
import { useLoad, type Loaded } from './useLoad';

interface UseAttempt {
  attempt: Loaded<TimedAttempt>;
  /** Starts over after a failure. */
  reload: () => void;
  /** Asks the server again without taking the page away. A failure changes nothing. */
  refresh: () => Promise<void>;
  /** Presses start. The answer replaces the attempt. */
  start: () => Promise<void>;
  /** Closes a question for good and opens the next one. */
  closeQuestion: (questionId: string) => Promise<void>;
  /** Hands in. There is no way back. */
  finish: () => Promise<void>;
}

/** One attempt of the signed-in candidate, kept in step with the server. */
export function useAttempt(id: string): UseAttempt {
  const { api } = useSession();
  const [latest, setLatest] = useState<TimedAttempt | null>(null);

  const ask = useCallback(
    async (method: 'GET' | 'POST', path: string) => {
      const sentAt = Date.now();
      const attempt = await api.send<Attempt>(method, path);
      return withClock(attempt, sentAt, Date.now());
    },
    [api],
  );
  const load = useCallback(() => ask('GET', `attempts/${id}`), [ask, id]);
  const [loaded, reload] = useLoad(load);

  const refresh = useCallback(async () => {
    try {
      setLatest(await load());
    } catch {
      // The page still knows enough to go on. The next answer of the candidate shows the problem.
    }
  }, [load]);
  const start = async () => setLatest(await ask('POST', `attempts/${id}/start`));
  const closeQuestion = async (questionId: string) =>
    setLatest(await ask('POST', `attempts/${id}/questions/${questionId}/close`));
  const finish = async () => setLatest(await ask('POST', `attempts/${id}/finish`));

  useEffect(() => {
    // A computer that slept, or whose clock was changed, gets the right time when somebody comes back.
    const onVisible = () => {
      if (document.visibilityState === 'visible') {
        void refresh();
      }
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => document.removeEventListener('visibilitychange', onVisible);
  }, [refresh]);

  const attempt: Loaded<TimedAttempt> = latest?.id === id ? { status: 'ready', data: latest } : loaded;
  return { attempt, reload, refresh, start, closeQuestion, finish };
}
