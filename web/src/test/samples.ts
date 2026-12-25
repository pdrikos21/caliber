/** Valid examples. A test starts from one of them and changes only what it is about. */
import type { Attempt, Question } from '../api/types';
import { MINUTE_MS } from '../domain/time';

/** An attempt that can start. */
export const ATTEMPT: Attempt = {
  id: 'a1',
  title: 'Junior backend developer',
  organizationName: 'Example Software',
  status: 'Waiting',
  canStart: true,
  durationMinutes: 90,
  questionCount: 2,
  totalPoints: 25,
  startBefore: '2027-01-08T16:00:00Z',
  startedAt: null,
  deadline: null,
  finishedAt: null,
  serverTime: '2027-01-01T10:00:00Z',
};

/** The same attempt while its time runs. */
export const running = (minutesLeft: number, serverTime = Date.now()): Attempt => ({
  ...ATTEMPT,
  status: 'Running',
  canStart: false,
  startedAt: new Date(serverTime - (90 - minutesLeft) * MINUTE_MS).toISOString(),
  deadline: new Date(serverTime + minutesLeft * MINUTE_MS).toISOString(),
  serverTime: new Date(serverTime).toISOString(),
});

export const PROGRAM: Question = {
  id: 'q1',
  position: 1,
  points: 20,
  title: 'Sum and average',
  kind: 'Stdio',
  statement: 'Read `n` numbers and print **their sum**.\n\n    1 2\n\n<script>alert(1)</script>',
  limits: { wallTimeMs: 1000, memoryMb: 128 },
  languages: [
    { id: 'l1', key: 'cpp', displayName: 'C++', version: 'C++20, GCC 14', timeMultiplier: 1 },
    { id: 'l2', key: 'python', displayName: 'Python', version: '3.14', timeMultiplier: 3 },
  ],
  visibleTests: [{ input: '1 2\n', expected: '3\n' }],
  hiddenTestCount: 3,
  options: [],
};

export const CHOICE: Question = {
  id: 'q2',
  position: 2,
  points: 5,
  title: 'The power cut',
  kind: 'MultipleChoice',
  statement: 'Which property is this?',
  limits: null,
  languages: [],
  visibleTests: [],
  hiddenTestCount: 0,
  options: ['Atomicity', 'Consistency', 'Isolation', 'Durability'].map((text) => ({ id: text.toLowerCase(), text })),
};
