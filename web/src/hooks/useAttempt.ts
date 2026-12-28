import { useCallback, useEffect, useState } from 'react';

import { ApiError } from '../api/errors';
import type { Attempt } from '../api/types';
import { MINUTE_MS, withClock, type TimedAttempt } from '../domain/time';
import { useSession } from '../session/session';
import { useLoad, type Loaded } from './useLoad';

interface UseAttempt {
  attempt: Loaded<TimedAttempt>;
  /** Starts over after a failure. */
  reload: () => void;
  /** Asks the server again without taking the page away. A failure changes nothing. */
  refresh: () => Promise<void>;
  /** Presses start. The answer replaces the attempt. When the notice on the page is out of date, the new one appears instead. */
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
    async (method: 'GET' | 'POST', path: string, body?: object) => {
      const sentAt = Date.now();
      const attempt = await api.send<Attempt>(method, path, body);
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
  const isRunning = attempt.status === 'ready' && attempt.data.status === 'Running';

  useEffect(() => {
    if (!isRunning) {
      return;
    }
    // The company can give more time while the clock runs.
    const timer = setInterval(() => void refresh(), MINUTE_MS);
    return () => clearInterval(timer);
  }, [isRunning, refresh]);

  const start = async () => {
    // Exactly what the page has shown, and not what the server knows by now.
    const shown = attempt.status === 'ready' ? attempt.data : null;
    const read = {
      knowsOfSimilarity: shown?.comparesSolutions ?? false,
      knowsOfEvents: shown?.recordsEvents ?? false,
      knowsOfWriting: shown?.recordsWriting ?? false,
      deletesAfterDays: shown?.deletesAfterDays ?? null,
    };
    try {
      setLatest(await ask('POST', `attempts/${id}/start`, read));
    } catch (error) {
      if (error instanceof ApiError && error.code === 'attempt.notice_changed') {
        await refresh();
      }
      throw error;
    }
  };
  return { attempt, reload, refresh, start, closeQuestion, finish };
}
