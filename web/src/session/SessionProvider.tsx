import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';

import { ApiClient } from '../api/client';
import { SessionContext, type SessionState } from './session';

/** Finds out once who is signed in, and tells every page when that changes. */
export function SessionProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<SessionState>({ status: 'loading' });
  const [api] = useState(
    () => new ApiClient((account) => setState(account ? { status: 'signedIn', account } : { status: 'signedOut' })),
  );

  const ask = useCallback(() => {
    // The answer arrives through the client. Only a failure has to be handled here.
    api.renew().catch(() => setState({ status: 'unreachable' }));
  }, [api]);
  const restore = useCallback(() => {
    setState({ status: 'loading' });
    ask();
  }, [ask]);

  useEffect(ask, [ask]);

  const value = useMemo(() => ({ state, api, restore }), [state, api, restore]);
  return <SessionContext value={value}>{children}</SessionContext>;
}
