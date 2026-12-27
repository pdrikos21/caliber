/** Hidden tests: what the company chooses, and what a candidate then hears about them. */
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type {
  Answers as Handed,
  Assessment,
  Attempt,
  HiddenFeedback,
  HiddenTests,
  SubmissionDetails,
  SubmissionSummary,
} from '../api/types';
import { attemptApi } from './attemptApi';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, JUDGED, NO_CRITERIA, SUMMARY, running } from './samples';

const DRAFT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Draft',
  isTimedPerQuestion: false,
  durationMinutes: 60,
  totalPoints: 0,
  languageIds: [],
  stamp: 'stamp-1',
  comparisonFrom: null,
  similarityFrom: null,
  recordsEvents: false,
  recordsWriting: false,
  hasPractice: false,
  hiddenFeedback: 'OnlyTheNumber',
  hintsAfterJudging: true,
  deletesAfterDays: null,
  deletesFrom: null,
  ...NO_CRITERIA,
  questions: [],
};

const recruiterApi = (assessment: Assessment) =>
  fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, assessment],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'PUT assessments/a1/hidden-tests': ({ body }) => [
      200,
      { ...assessment, hiddenFeedback: (body as { feedback: HiddenFeedback }).feedback, stamp: 'stamp-2' },
    ],
  });

/** An answer whose visible test passed. The rest is one number, or nothing yet. */
const handedIn = (hiddenTests: HiddenTests): Answers => {
  const passedTests = 1 + (hiddenTests.passed ?? 0);
  const line: SubmissionSummary = {
    ...SUMMARY,
    verdict: null,
    passedTests,
    judgedTests: 1 + (hiddenTests.passed === null ? 0 : hiddenTests.total),
    hiddenTests,
  };
  const submission: SubmissionDetails = {
    ...JUDGED,
    verdict: null,
    tests: [{ ...JUDGED.tests[0]!, verdict: 'Accepted' }],
    hiddenTests,
  };
  const answers: Handed = { questionIds: ['q1', 'q2'], submissions: [line], choices: [] };
  return {
    'GET attempts/a1/answers': () => [200, answers],
    'GET submissions/s1': () => [200, submission],
    'GET submissions/s1/report': () => [200, { isAvailable: true, compilerOutput: null, tests: [] }],
  };
};

test('a company chooses in the draft what candidates hear', async () => {
  const received = recruiterApi(DRAFT);
  openPage('/assessments/a1');
  const setting = within(await screen.findByRole('region', { name: 'Hidden tests' }));
  const chosen = () => setting.getAllByRole<HTMLInputElement>('radio').filter(({ checked }) => checked);
  expect(setting.getAllByRole('radio')).toHaveLength(3);
  expect(chosen()[0]?.closest('label')?.textContent).toMatch(/^How many of them passed/);
  await userEvent.click(setting.getByRole('radio', { name: /^Nothing until the end/ }));
  await waitFor(() => expect(chosen()[0]?.closest('label')?.textContent).toMatch(/^Nothing until the end/));
  expect(received.filter(({ request }) => request.startsWith('PUT')).map(({ body }) => body)).toEqual([{ feedback: 'AfterTheEnd' }]);
});

test('after publishing, the choice can only be read', async () => {
  recruiterApi({ ...DRAFT, status: 'Published', hiddenFeedback: 'EachTest' });
  openPage('/assessments/a1');
  const setting = within(await screen.findByRole('region', { name: 'Hidden tests' }));
  expect(setting.getByText('Candidates hear after a submission: the verdict of each one.')).toBeDefined();
  expect(setting.queryByRole('radio')).toBeNull();
});

test.each<[HiddenFeedback, RegExp]>([
  ['EachTest', /the verdict of each one, but not what it contains/],
  ['OnlyTheNumber', /how many of them passed, but not which/],
  ['AfterTheEnd', /only about the visible ones/],
])('a candidate knows before the start: %s', async (hiddenFeedback, sentence) => {
  attemptApi({ ...ATTEMPT, hiddenFeedback });
  openPage('/attempts/a1');
  expect(await screen.findByText(sentence)).toBeDefined();
});

test('one number stands for all hidden tests', async () => {
  attemptApi(running(60), handedIn({ passed: 1, total: 3 }));
  openPage('/attempts/a1/questions/1');
  expect(await screen.findByText('1 of 3 hidden tests passed.')).toBeDefined();
  expect(screen.getByText('2 of 4 tests passed')).toBeDefined();
  expect(screen.getByText('Visible tests passed')).toBeDefined();
  // Only the visible test has a row, so nobody sees which hidden one failed.
  expect(screen.queryByText('hidden')).toBeNull();
  expect(screen.getAllByText('Accepted')).toHaveLength(1);
});

test('until the end, the page only says that hidden tests ran', async () => {
  attemptApi(running(60), handedIn({ passed: null, total: 3 }));
  openPage('/attempts/a1/questions/1');
  expect(await screen.findByText(/^3 hidden tests ran as well. You read how many passed when/)).toBeDefined();
  expect(screen.getByText('1 of 1 visible tests passed')).toBeDefined();
});

test('after the end, every question says how far it came', async () => {
  const over: Attempt = {
    ...ATTEMPT,
    status: 'Finished',
    canStart: false,
    startedAt: '2027-01-01T10:00:00Z',
    finishedAt: '2027-01-01T11:00:00Z',
  };
  const line = (id: string, questionId: string, passedTests: number): SubmissionSummary => ({
    ...SUMMARY,
    id,
    questionId,
    verdict: passedTests === 4 ? 'Accepted' : null,
    passedTests,
    judgedTests: 4,
    hiddenTests: { passed: passedTests === 0 ? 0 : passedTests - 1, total: 3 },
  });
  let isJudged = false;
  attemptApi(over, {
    'GET attempts/a1/comparison': () => [200, { betterThan: null, others: null }],
    'GET attempts/a1/answers': () => [
      200,
      {
        // The third one is multiple choice, so it has no tests.
        questionIds: ['q1', 'q2', 'q3', 'q4', 'q5'],
        submissions: [
          { ...SUMMARY, id: 's1', questionId: 'q5', status: 'Queued', verdict: null, passedTests: 0, judgedTests: 0 },
          line('s2', 'q1', 3),
          line('s3', 'q1', 2),
          line('s4', 'q2', 4),
          line('s5', 'q4', 0),
        ],
        choices: [{ questionId: 'q3', optionId: 'isolation' }],
      },
    ],
    'GET submissions/s1': () => [
      200,
      isJudged ? { ...JUDGED, questionId: 'q5' } : { ...JUDGED, questionId: 'q5', status: 'Running', verdict: null, tests: [] },
    ],
  });
  openPage('/attempts/a1');
  const part = within(await screen.findByRole('region', { name: 'Your programs and queries' }));
  const lines = () => part.getAllByRole('status').map(({ parentElement }) => parentElement!.textContent);
  expect(lines()).toEqual([
    'Question 1At best, 3 of 4 tests passed.',
    'Question 2All 4 tests passed.',
    'Question 4No test passed.',
    'Question 5Waiting for the verdict.',
  ]);
  isJudged = true;
  expect(await part.findByText('At best, 1 of 4 tests passed.', {}, { timeout: 5000 })).toBeDefined();
});
