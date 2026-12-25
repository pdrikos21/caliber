import { vi } from 'vitest';

import type { Account, Role } from '../api/types';

/** What the api got. */
export interface Sent {
  /** For example "POST auth/login". */
  request: string;
  body: unknown;
  authorization: string | null;
}

/** An answer: the status and, for most of them, a body. */
type Answer = [status: number, body?: object];

/** Answers per request, for example { 'GET attempts': () => [200, []] }. */
export type Answers = Record<string, (sent: Sent) => Answer>;

/**
 * Takes the place of the api. Nobody is signed in unless the answers say so, and a request that
 * a test does not expect fails loudly.
 * @returns Every request that arrives, in order.
 */
export function fakeApi(answers: Answers): Sent[] {
  const all: Answers = { 'POST auth/refresh': () => [401, { code: 'auth.session_over' }], ...answers };
  const received: Sent[] = [];
  vi.stubGlobal('fetch', async (address: string, { method = 'GET', body, headers }: RequestInit) => {
    const sent: Sent = {
      request: `${method} ${address.replace('/api/', '')}`,
      body: typeof body === 'string' ? JSON.parse(body) : undefined,
      authorization: new Headers(headers).get('Authorization'),
    };
    received.push(sent);
    const answer = all[sent.request];
    if (!answer) {
      return new Response(null, { status: 404 });
    }
    const [status, content] = answer(sent);
    return new Response(content ? JSON.stringify(content) : null, { status });
  });
  return received;
}

/** A person of this role. */
export const accountOf = (role: Role): Account => ({
  id: `id-of-${role}`,
  email: `${role.toLowerCase()}@example.com`,
  fullName: `Maria ${role}`,
  role,
});

/** The answer to a successful sign-in. */
export const sessionOf = (role: Role, accessToken = 'token-1'): Answer => [200, { accessToken, account: accountOf(role) }];
