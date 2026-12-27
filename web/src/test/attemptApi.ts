import type { Attempt } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { CHOICE, PROGRAM } from './samples';

/** An api with one attempt. Its state can change while the page is open. */
export function attemptApi(first: Attempt, more: Answers = {}) {
  let attempt = first;
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Candidate'),
    'GET attempts/a1': () => [200, attempt],
    'GET attempts/a1/questions': () => [200, [PROGRAM, CHOICE]],
    'GET attempts/a1/answers': () => [200, { questionIds: ['q1', 'q2'], submissions: [], choices: [] }],
    ...more,
  });
  return {
    change: (next: Attempt) => {
      attempt = next;
    },
    /** The bodies of all requests of one kind. */
    bodies: (request: string) => received.filter((sent) => sent.request === request).map(({ body }) => body),
  };
}
