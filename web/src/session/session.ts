import { createContext, use } from 'react';
import type { Location } from 'react-router';

import type { ApiClient } from '../api/client';
import type { Account } from '../api/types';

/** Who sits in front of the screen, as far as we know. */
export type SessionState =
  | { status: 'loading' }
  | { status: 'unreachable' }
  | { status: 'signedOut' }
  | { status: 'signedIn'; account: Account };

export interface SessionValue {
  state: SessionState;
  api: ApiClient;
  /** Asks the server again who is signed in. */
  restore: () => void;
}

export const SessionContext = createContext<SessionValue | null>(null);

/** The session. Every page is inside its provider, so a missing one is a mistake of ours. */
export function useSession(): SessionValue {
  const value = use(SessionContext);
  if (!value) {
    throw new Error('useSession needs a SessionProvider around it');
  }
  return value;
}

/** What a link to the sign-in page carries along, so the person comes back afterwards. */
export interface ReturnState {
  from: string;
}

/** The current address as a return state. The secret of an invitation is part of it. */
export const returnTo = ({ pathname, search, hash }: Location): ReturnState => ({ from: pathname + search + hash });

/** Where to go after signing in. The state comes from the history of the browser, so it is checked. */
export function returnAddress({ state }: Location): string {
  const from = (state as Partial<ReturnState> | null)?.from;
  return typeof from === 'string' && from.startsWith('/') ? from : '/';
}
