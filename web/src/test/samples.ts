/** Valid examples. A test starts from one of them and changes only what it is about. */
import type { Assessment, Attempt, Question, Review, ReviewList, SubmissionDetails, SubmissionSummary } from '../api/types';
import { MINUTE_MS } from '../domain/time';

/** An assessment in which nobody gives grades. */
export const NO_CRITERIA: Pick<Assessment, 'highestGrade' | 'criteria' | 'areCriteriaFixed'> = {
  highestGrade: 5,
  criteria: [],
  areCriteriaFixed: false,
};

/** Nobody has an opinion about a candidate, and nobody has decided. */
export const NO_REVIEW: Review = {
  highestGrade: 5,
  criteria: [],
  stamp: 'stamp-1',
  showsOthers: false,
  own: null,
  others: [],
  team: null,
  decisions: [],
  note: null,
};

/** The same for a whole assessment. */
export const NO_REVIEWS: ReviewList = { highestGrade: 5, hasCriteria: false, candidates: [] };

/** An attempt that can start. */
export const ATTEMPT: Attempt = {
  id: 'a1',
  title: 'Junior backend developer',
  organizationName: 'Example Software',
  status: 'Waiting',
  canStart: true,
  isTimedPerQuestion: false,
  durationMinutes: 90,
  extraMinutes: 0,
  questionCount: 2,
  totalPoints: 25,
  startBefore: '2027-01-08T16:00:00Z',
  startedAt: null,
  deadline: null,
  finishedAt: null,
  openQuestion: null,
  comparesSolutions: false,
  recordsEvents: false,
  recordsWriting: false,
  offersPractice: false,
  hiddenFeedback: 'OnlyTheNumber',
  deletesAfterDays: null,
  deletesAt: null,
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

/** An attempt with a time per question. The question at this position is open. */
export const oneByOne = (position: number, minutesLeft: number, serverTime = Date.now()): Attempt => ({
  ...running(60, serverTime),
  isTimedPerQuestion: true,
  openQuestion: {
    id: `q${position}`,
    position,
    minutes: 10,
    deadline: new Date(serverTime + minutesLeft * MINUTE_MS).toISOString(),
  },
});

export const PROGRAM: Question = {
  id: 'q1',
  position: 1,
  points: 20,
  title: 'Sum and average',
  kind: 'Stdio',
  statement: 'Read `n` numbers and print **their sum**.\n\n    1 2\n\n<script>alert(1)</script>',
  limits: { wallTimeMs: 1000, memoryMb: 128 },
  orderMatters: false,
  languages: [
    { id: 'l1', key: 'cpp', displayName: 'C++', version: 'C++20, GCC 14', timeMultiplier: 1, starterCode: null },
    { id: 'l2', key: 'python', displayName: 'Python', version: '3.14', timeMultiplier: 3, starterCode: null },
  ],
  visibleTests: [{ position: 1, input: '1 2\n', expected: '3\n' }],
  hiddenTestCount: 3,
  leftOutTests: 0,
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
  orderMatters: false,
  languages: [],
  visibleTests: [],
  hiddenTestCount: 0,
  leftOutTests: 0,
  options: ['Atomicity', 'Consistency', 'Isolation', 'Durability'].map((text) => ({ id: text.toLowerCase(), text })),
};

/** Its visible test has two customers, and the second one has no order. */
export const QUERY: Question = {
  ...PROGRAM,
  title: 'The best customers',
  kind: 'Sql',
  statement: 'Return every customer with the sum of the orders.',
  orderMatters: true,
  languages: [{ id: 'l7', key: 'sql', displayName: 'SQL', version: 'SQLite 3.46', timeMultiplier: 2, starterCode: null }],
  visibleTests: [{ position: 1, input: 'CREATE TABLE customers (name TEXT);', expected: '[["Ada", 15], ["Bob", null]]' }],
};

/** A program that waits for a runner. */
export const QUEUED: SubmissionDetails = {
  id: 's1',
  questionId: 'q1',
  languageId: 'l1',
  status: 'Queued',
  submittedAt: '2027-01-01T10:05:00Z',
  source: 'int main() {}',
  verdict: null,
  tests: [],
  hiddenTests: null,
};

/** The same program after the judging: the visible test failed, one hidden test passed. */
export const JUDGED: SubmissionDetails = {
  ...QUEUED,
  status: 'Completed',
  verdict: 'WrongAnswer',
  tests: [
    { position: 1, isHidden: false, verdict: 'WrongAnswer', wallTimeMs: 120, cpuTimeMs: 95, peakMemoryKb: 9_216, isLeftOut: false },
    { position: 2, isHidden: true, verdict: 'Accepted', wallTimeMs: null, cpuTimeMs: null, peakMemoryKb: null, isLeftOut: false },
    { position: 3, isHidden: true, verdict: 'TimeLimitExceeded', wallTimeMs: null, cpuTimeMs: null, peakMemoryKb: null, isLeftOut: false },
    { position: 4, isHidden: true, verdict: 'Skipped', wallTimeMs: null, cpuTimeMs: null, peakMemoryKb: null, isLeftOut: false },
  ],
};

/** How a judged program stands in the list of answers. */
export const SUMMARY: SubmissionSummary = {
  id: 's1',
  questionId: 'q1',
  languageId: 'l1',
  status: 'Completed',
  submittedAt: '2027-01-01T10:05:00Z',
  verdict: 'WrongAnswer',
  passedTests: 1,
  judgedTests: 4,
  hiddenTests: null,
};
