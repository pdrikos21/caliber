import { useEffect, useState } from 'react';

import type { SolutionCheck } from '../api/types';
import { useSession } from '../session/session';

/** How often the page asks whether the solution is judged. */
const ASK_EVERY_MS = 1000;

/**
 * The newest check of a reference solution, or null until the first answer. While it waits for
 * its verdict, the page asks every second.
 */
export function useSolutionCheck(questionId: string): [SolutionCheck | null, checkAgain: () => Promise<void>] {
  const { api } = useSession();
  const [check, setCheck] = useState<SolutionCheck | null>(null);

  const isWaiting = check === null || check.status === 'Queued';
  useEffect(() => {
    if (!isWaiting) {
      return;
    }
    let timer = 0;
    let isCurrent = true;
    const ask = async () => {
      // Without an answer, the check simply keeps waiting. The next round asks again.
      const answer = await api.send<SolutionCheck>('GET', `problems/${questionId}/check`).catch(() => null);
      if (!isCurrent) {
        return;
      }
      if (answer) {
        setCheck(answer);
      }
      timer = window.setTimeout(() => void ask(), ASK_EVERY_MS);
    };
    void ask();
    return () => {
      isCurrent = false;
      window.clearTimeout(timer);
    };
  }, [api, questionId, isWaiting]);

  const checkAgain = async () => setCheck(await api.send<SolutionCheck>('POST', `problems/${questionId}/check`));

  return [check, checkAgain];
}
