/** Who did how well: the ranking, the answers of one candidate, and what candidates hear. */
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, AttemptResult, Ranking, RankingEntry, Report, SubmittedCode } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, NO_CRITERIA, NO_REVIEW, NO_REVIEWS } from './samples';

const BEST: RankingEntry = {
  attemptId: 't1',
  candidateName: 'Eleni',
  candidateEmail: 'eleni@example.com',
  status: 'Finished',
  startedAt: '2027-01-01T10:00:00Z',
  score: 25,
  isFinal: true,
  deletesAt: null,
  betterThan: 100,
  questionScores: [20, 5],
  skillScores: [],
};
const RANKING: Ranking = {
  assessmentTitle: 'Junior backend developer',
  totalPoints: 25,
  isFinal: false,
  countedCandidates: 2,
  questions: [
    { id: 'q1', position: 1, title: 'Sum and average', points: 20, leftOutTests: 0, answered: 2, solved: 1, seconds: 385 },
    { id: 'q2', position: 2, title: 'The power cut', points: 5, leftOutTests: 0, answered: 1, solved: 1, seconds: 20 },
  ],
  skills: [],
  candidates: [
    BEST,
    { ...BEST, attemptId: 't2', candidateName: 'Nikos', score: 6.66, betterThan: 0, questionScores: [6.66, 0] },
    { ...BEST, attemptId: 't3', candidateName: 'Maria', score: 5, isFinal: false, betterThan: null, questionScores: [0, 5] },
    { ...BEST, attemptId: 't4', candidateName: 'Petros', status: 'Waiting', startedAt: null, score: 0, betterThan: null, questionScores: [0, 0] },
  ],
};

const ASSESSMENT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Published',
  isTimedPerQuestion: false,
  durationMinutes: 60,
  totalPoints: 25,
  languageIds: [],
  stamp: 'stamp-1',
  comparisonFrom: 60,
  similarityFrom: null,
  recordsEvents: false,
  recordsWriting: false,
  hasPractice: false,
  hiddenFeedback: 'OnlyTheNumber',
  hintsAfterJudging: true,
  deletesAfterDays: null,
  deletesFrom: null,
  ...NO_CRITERIA,
  questions: [
    {
      id: 'q1',
      problemId: 'p1',
      position: 1,
      points: 20,
      minutes: null,
      languageIds: [],
      skills: [],
      title: 'Sum and average',
      kind: 'Stdio',
      difficulty: 'Easy',
      version: 2,
      newestVersion: 3,
      leftOutTests: 0,
    },
  ],
};

const RESULT: AttemptResult = {
  candidateName: 'Nikos',
  candidateEmail: 'nikos@example.com',
  assessmentTitle: 'Junior backend developer',
  status: 'Finished',
  score: 6.66,
  totalPoints: 25,
  isFinal: true,
  deletesAt: null,
  startedAt: '2027-01-01T10:00:00Z',
  endsAt: '2027-01-01T10:10:30Z',
  timeUsed: 18,
  knowsOfEvents: false,
  knowsOfWriting: false,
  skills: [],
  questions: [
    {
      id: 'q1',
      position: 1,
      title: 'Sum and average',
      kind: 'Stdio',
      points: 20,
      score: 6.66,
      isChoiceRight: null,
      chosenOption: null,
      leftOutTests: 0,
      skills: [],
      submissions: [
        {
          id: 's2',
          languageId: 'l2',
          submittedAt: '2027-01-01T10:09:00Z',
          status: 'Failed',
          verdict: null,
          score: null,
          failureCode: 'imageNotFound',
        },
        {
          id: 's1',
          languageId: 'l2',
          submittedAt: '2027-01-01T10:05:00Z',
          status: 'Completed',
          verdict: 'WrongAnswer',
          score: 6.66,
          failureCode: null,
        },
      ],
    },
    {
      id: 'q2',
      position: 2,
      title: 'The power cut',
      kind: 'MultipleChoice',
      points: 5,
      score: 0,
      isChoiceRight: false,
      chosenOption: 'Isolation',
      leftOutTests: 0,
      skills: [],
      submissions: [],
    },
  ],
};
/** One test passed. The four others failed, all of them hidden. */
const CODE: SubmittedCode = {
  languageKey: 'python',
  language: 'Python (3.14)',
  timeMultiplier: 3,
  source: 'print(3)',
  submittedAt: '2027-01-01T10:05:00.000Z',
  rejudgedAt: null,
  judgedAt: '2027-01-01T10:05:02.400Z',
  compileTimeMs: null,
  judgingTimeMs: 1900,
  tests: [1, 2, 3, 4, 5].map((position) => ({
    position,
    isHidden: position > 1,
    verdict: position === 1 ? 'Accepted' : 'WrongAnswer',
    wallTimeMs: 100 + position,
    cpuTimeMs: 90,
    peakMemoryKb: 10_240 + position * 1024,
    isLeftOut: false,
  })),
};
const REPORT: Report = {
  isAvailable: true,
  compilerOutput: null,
  tests: CODE.tests.map(({ position }) => ({
    position,
    exitCode: 0,
    stdout: { text: `printed ${position}`, isCut: false },
    stderr: { text: '', isCut: false },
  })),
};

function recruiterApi(more: Answers = {}) {
  return fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [
      200,
      [{ id: 'l2', key: 'python', timeMultiplier: 3, displayName: 'Python', version: '3.14', kind: 'Stdio', isEnabled: true }],
    ],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'GET assessments/a1/results': () => [200, RANKING],
    'GET assessments/a1/reviews': () => [200, NO_REVIEWS],
    'GET results/t2': () => [200, RESULT],
    'GET results/t2/review': () => [200, NO_REVIEW],
    'GET results/submissions/s1': () => [200, CODE],
    'GET results/submissions/s1/report': () => [200, REPORT],
    'GET problems/p1/versions/2': () => [
      200,
      {
        limits: { wallTimeMs: 1000, memoryMb: 128 },
        tests: [1, 2, 3, 4, 5].map((number) => ({ input: `input ${number}`, expected: `expected ${number}` })),
      },
    ],
    ...more,
  });
}

test('the ranking shows percentages and points, and nothing before the start', async () => {
  recruiterApi();
  openPage('/assessments/a1/results');
  await screen.findByRole('heading', { level: 1, name: 'Results of "Junior backend developer"' });
  const [people, questions] = screen.getAllByRole('table');
  const cellsOf = (table: HTMLElement) =>
    within(table).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').map(({ textContent }) => textContent));
  expect(cellsOf(people!)).toEqual([
    ['Finished', '100%', '25', '20', '5'],
    ['Finished', '0%', '6.66', '6.66', '0'],
    ['FinishedWaits for a verdict', '', '5', '0', '5'],
    ['Not started', '', '', '', ''],
  ]);
  expect(screen.getByText(/The order can still change/)).toBeDefined();
  // A percentage never stands without its number of people, and two people say little.
  expect(cellsOf(questions!)).toEqual([
    ['20', '50% 1 of 2', '0', 'about 6 min'],
    ['5', '50% 1 of 2', '1', 'under 1 min'],
  ]);
  expect(screen.getByText(/2 candidates who finished/).textContent).toContain('So few people say little about a question.');

  await userEvent.click(screen.getByRole('link', { name: 'Nikos' }));
  await screen.findByRole('heading', { level: 1, name: 'Nikos' });
});

test('a recruiter reads the code and the failed tests, hidden ones as well', async () => {
  recruiterApi();
  openPage('/assessments/a1/results/t2');
  await screen.findByText('Isolation');
  expect(screen.getByText('Wrong')).toBeDefined();

  const counting = screen.getByRole('button', { name: /This one counts/ });
  expect(counting.textContent).toContain('6.66 / 20');
  await userEvent.click(counting);
  // The limit of the version that was judged, times the factor of Python.
  expect(await screen.findByRole('img', { name: 'Test times 102 milliseconds, limit 3000 milliseconds.' })).toBeDefined();
  const host = [...document.querySelectorAll('li div')].find((element) => element.shadowRoot)!;
  expect(host.shadowRoot!.querySelector('.cm-content')!.textContent).toBe('print(3)');

  expect(screen.getByText('12.0 MB')).toBeDefined();
  const steps = screen.getByRole('heading', { name: 'From the candidate to the verdict' }).closest('section')!;
  expect(within(steps).getAllByRole('listitem').map(({ textContent }) => textContent)).toEqual([
    'Waiting for a runner500 ms',
    'Preparing 5 sandboxes1.4 s',
    'Running 5 tests450 ms of work for the processor515 ms',
  ]);

  expect(screen.getByText('input 2')).toBeDefined();
  expect(screen.getByText('expected 2')).toBeDefined();
  expect(screen.getByText('printed 2')).toBeDefined();
  expect(screen.queryByText('input 5')).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Show 1 more failed test' }));
  expect(screen.getByText('input 5')).toBeDefined();
});

test('a program that Caliber could not judge is judged again', async () => {
  const received = recruiterApi({ 'POST submissions/s2/rejudge': () => [202] });
  openPage('/assessments/a1/results/t2');
  await userEvent.click(await screen.findByRole('button', { name: /System error/ }));
  await userEvent.click(await screen.findByRole('button', { name: 'Judge it again' }));
  await waitFor(() => expect(received.filter(({ request }) => request === 'GET results/t2')).toHaveLength(2));
  expect(received.some(({ request }) => request === 'POST submissions/s2/rejudge')).toBe(true);
});

test('a company decides from which percentage on candidates hear about it', async () => {
  const received = recruiterApi({
    'PUT assessments/a1/comparison': ({ body }) => [
      200,
      { ...ASSESSMENT, comparisonFrom: (body as { from: number | null }).from },
    ],
  });
  openPage('/assessments/a1');
  const field = await screen.findByLabelText<HTMLInputElement>('Only from this percentage on');
  expect(field.value).toBe('60');
  // Nothing has changed yet, so there is nothing to save.
  expect(screen.queryByRole('button', { name: 'Save this setting' })).toBeNull();
  await userEvent.clear(field);
  await userEvent.type(field, '75');
  await userEvent.click(screen.getByRole('button', { name: 'Save this setting' }));
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Save this setting' })).toBeNull());

  await userEvent.click(screen.getByRole('checkbox', { name: /After finishing/ }));
  await userEvent.click(screen.getByRole('button', { name: 'Save this setting' }));
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Save this setting' })).toBeNull());
  expect(received.filter(({ request }) => request.startsWith('PUT')).map(({ body }) => body)).toEqual([
    { from: 75 },
    { from: null },
  ]);
});

test('a candidate hears good news, and no word about a missing percentage', async () => {
  const finished = { ...ATTEMPT, status: 'Finished', canStart: false, finishedAt: '2027-01-01T11:00:00Z' };
  fakeApi({
    'POST auth/refresh': () => sessionOf('Candidate'),
    'GET attempts': () => [
      200,
      [finished, { ...finished, id: 'a2', title: 'Second' }, { ...finished, id: 'a3', title: 'Third' }, { ...ATTEMPT, id: 'a4' }],
    ],
    'GET attempts/a1/comparison': () => [200, { betterThan: 72, others: 18 }],
    'GET attempts/a2/comparison': () => [200, { betterThan: 100, others: 4 }],
    'GET attempts/a3/comparison': () => [200, { betterThan: null, others: null }],
  });
  openPage('/attempts');
  expect(await screen.findByText('You did better than 72% of the 18 other candidates so far.')).toBeDefined();
  expect(await screen.findByText('You did better than all 4 other candidates so far.')).toBeDefined();
  expect(screen.getAllByText(/better than/)).toHaveLength(2);
});
