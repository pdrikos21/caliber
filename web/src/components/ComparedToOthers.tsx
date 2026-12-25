import { useCallback } from 'react';

import type { Comparison } from '../api/types';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/**
 * Good news for a candidate who has finished. In every other case it shows nothing, also while
 * loading and after an error: a sentence about a missing percentage would only make people wonder.
 */
export function ComparedToOthers({ attemptId }: { attemptId: string }) {
  const { api } = useSession();
  const load = useCallback(() => api.send<Comparison>('GET', `attempts/${attemptId}/comparison`), [api, attemptId]);
  const [comparison] = useLoad(load);
  if (comparison.status !== 'ready' || comparison.data.betterThan === null) {
    return null;
  }
  const { betterThan, others } = comparison.data;
  return (
    <p className="mt-2 font-semibold text-accepted">
      {betterThan === 100
        ? `You did better than all ${others} other candidates so far.`
        : `You did better than ${betterThan}% of the ${others} other candidates so far.`}
    </p>
  );
}
