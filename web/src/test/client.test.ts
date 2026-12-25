/** The part of the web app that nobody sees: how a session stays alive. */
import { expect, test, vi } from 'vitest';

import { ApiClient } from '../api/client';
import type { Account } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';

/** An api whose access tokens expire: it accepts only the newest one. */
function expiringApi(renewed: Answers['POST auth/refresh']) {
  let renewals = 0;
  const received = fakeApi({
    'POST auth/login': () => sessionOf('Candidate', 'old'),
    'POST auth/refresh': (sent) => {
      renewals++;
      return renewed!(sent);
    },
    'GET attempts': ({ authorization }) => (authorization === 'Bearer new' ? [200, []] : [401]),
  });
  return { received, renewals: () => renewals };
}

test('an expired token is renewed once, also when many requests need it', async () => {
  const api = expiringApi(() => sessionOf('Candidate', 'new'));
  const client = new ApiClient(vi.fn());
  await client.enter('auth/login', {});

  const answers = await Promise.all([1, 2, 3].map(() => client.send('GET', 'attempts')));
  expect(answers).toEqual([[], [], []]);
  expect(api.renewals()).toBe(1);
});

test('a request is not repeated for another person', async () => {
  // Somebody signed in as a recruiter in another tab, and the cookie belongs to both tabs.
  const api = expiringApi(() => sessionOf('Recruiter', 'new'));
  const seen: (Account | null)[] = [];
  const client = new ApiClient((account) => seen.push(account));
  await client.enter('auth/login', {});

  await expect(client.send('GET', 'attempts')).rejects.toMatchObject({ status: 401 });
  expect(api.received.filter(({ request }) => request === 'GET attempts')).toHaveLength(1);
  expect(seen.at(-1)?.role).toBe('Recruiter');
});

test('the end of the session is announced', async () => {
  expiringApi(() => [401]);
  const onAccount = vi.fn();
  const client = new ApiClient(onAccount);
  await client.enter('auth/login', {});

  await expect(client.send('GET', 'attempts')).rejects.toThrow('Sign in again');
  expect(onAccount).toHaveBeenLastCalledWith(null);
});

test('a server that is away does not end the session', async () => {
  expiringApi(() => [502]);
  const onAccount = vi.fn();
  const client = new ApiClient(onAccount);
  await client.enter('auth/login', {});

  await expect(client.send('GET', 'attempts')).rejects.toThrow('cannot be reached');
  expect(onAccount).toHaveBeenCalledTimes(1);
});
