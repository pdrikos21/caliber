import { useEffect, useState } from 'react';

import { Recorder } from '../activity/recorder';
import type { TimedAttempt } from '../domain/time';
import { useSession } from '../session/session';

/** Notes what the candidate was told about, as long as the time runs. Null when that is nothing. */
export function useRecorder({ id, startedAt, clockOffsetMs, recordsEvents, recordsWriting }: TimedAttempt): Recorder | null {
  const { api } = useSession();
  // One for the whole attempt. What was announced, and when it started, never change afterwards.
  const [recorder] = useState(() =>
    recordsEvents || recordsWriting
      ? new Recorder({
          events: recordsEvents,
          writing: recordsWriting,
          startedAt: Date.parse(startedAt!),
          send: (chunk, isUrgent) => api.send('POST', `attempts/${id}/activity`, chunk, { keepalive: isUrgent }),
        })
      : null,
  );
  // Before the start, so that the first moment has the right time already.
  useEffect(() => recorder?.setClock(clockOffsetMs), [recorder, clockOffsetMs]);
  useEffect(() => {
    recorder?.start();
    return () => recorder?.stop();
  }, [recorder]);
  return recorder;
}
