/** Similar solutions: the setting, what candidates read before they start, and both solutions next to each other. */
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, SimilarPair, Similarity, SubmittedCode } from '../api/types';
import { attemptApi } from './attemptApi';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, NO_CRITERIA, running } from './samples';

const ASSESSMENT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Published',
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
const PAIR: SimilarPair = {
  questionPosition: 1,
  questionTitle: 'Sum and average',
  language: 'Python (3.14)',
  percent: 100,
  percentWithNames: 14,
  first: {
    attemptId: 't1',
    candidateName: 'Eleni',
    candidateEmail: 'eleni@example.com',
    submissionId: 's1',
    lines: [{ from: 1, to: 2 }],
  },
  second: {
    attemptId: 't2',
    candidateName: 'Nikos',
    candidateEmail: 'nikos@example.com',
    submissionId: 's2',
    // The last one is longer than the text, which must not break the page.
    lines: [{ from: 2, to: 3 }, { from: 5, to: 9 }],
  },
};
const FOUND: Similarity = {
  assessmentTitle: 'Junior backend developer',
  from: 70,
  compared: 3,
  notTold: 1,
  notJudged: 0,
  leftOut: 0,
  tooShort: 0,
  pairCount: 1,
  pairs: [PAIR],
};
const codeOf = (source: string): SubmittedCode => ({
  languageKey: 'python',
  language: 'Python (3.14)',
  timeMultiplier: 3,
  source,
  submittedAt: '2027-01-01T10:05:00Z',
  rejudgedAt: null,
  judgedAt: null,
  compileTimeMs: null,
  judgingTimeMs: null,
  tests: [],
});

const recruiterApi = (more: Answers = {}) =>
  fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'GET assessments/a1/similarity': () => [200, FOUND],
    'GET results/submissions/s1': () => [200, codeOf('a = 1\nb = 2\n')],
    'GET results/submissions/s2': () => [200, codeOf('# mine\r\nx = 1\r\ny = 2\r\n\r\nprint(x)')],
    ...more,
  });

test('a company switches the comparison on, and then finds the page', async () => {
  const received = recruiterApi({
    'PUT assessments/a1/similarity': ({ body }) => [
      200,
      { ...ASSESSMENT, similarityFrom: (body as { from: number | null }).from },
    ],
  });
  openPage('/assessments/a1');
  const setting = within(await screen.findByRole('region', { name: 'Similar solutions' }));
  // Off at the start, and nothing leads to a page that would be empty.
  expect(setting.getByRole<HTMLInputElement>('checkbox').checked).toBe(false);
  expect(screen.queryByRole('link', { name: 'Similar solutions' })).toBeNull();

  await userEvent.click(setting.getByRole('checkbox'));
  expect(setting.getByLabelText<HTMLInputElement>('Pairs from this percentage on').value).toBe('70');
  expect(setting.getByText(/Candidates read about it before they start/)).toBeDefined();
  await userEvent.click(setting.getByRole('button', { name: 'Save this setting' }));
  await userEvent.click(await screen.findByRole('link', { name: 'Similar solutions' }));
  await screen.findByRole('heading', { level: 1, name: 'Similar solutions of "Junior backend developer"' });
  expect(received.find(({ request }) => request.startsWith('PUT'))?.body).toEqual({ from: 70 });
});

test('a pair opens with both solutions, and the shared lines are marked', async () => {
  const received = recruiterApi();
  openPage('/assessments/a1/similar');
  const row = await screen.findByRole('button', { name: /Eleni and Nikos/ });
  expect(row.textContent).toContain('100%');
  expect(row.textContent).toContain('14% with the same names');
  expect(screen.getByText('3 finished candidates compared. Pairs count from 70% on.')).toBeDefined();
  expect(screen.getByText(/1 other candidate left out/)).toBeDefined();
  expect(screen.queryByText(/solutions? left out/)).toBeNull();
  // The code is only loaded when somebody wants to read it.
  expect(received.some(({ request }) => request.includes('submissions'))).toBe(false);

  await userEvent.click(row);
  const first = await screen.findByRole('region', { name: 'Eleni' });
  const second = screen.getByRole('region', { name: 'Nikos' });
  expect(markedIn(first)).toEqual(['a = 1', 'b = 2']);
  expect(markedIn(second)).toEqual(['x = 1', 'y = 2', 'print(x)']);
  expect(within(first).getByText(/2 shared lines: 1 to 2\./)).toBeDefined();
  expect(within(second).getByRole('link', { name: 'Nikos' }).getAttribute('href')).toBe('/assessments/a1/results/t2');
});

test('no pairs, and a service that is away, are said in words', async () => {
  let isAway = true;
  recruiterApi({
    'GET assessments/a1/similarity': () =>
      isAway
        ? [503, { code: 'similarity.unavailable', detail: 'The solutions cannot be compared right now.' }]
        : [200, { ...FOUND, notTold: 0, tooShort: 2, pairCount: 0, pairs: [] }],
  });
  openPage('/assessments/a1/similar');
  expect((await screen.findByRole('alert')).textContent).toBe('The solutions cannot be compared right now.');
  isAway = false;
  await userEvent.click(screen.getByRole('button', { name: 'Try again' }));
  expect(await screen.findByText('No two solutions share 70% or more.')).toBeDefined();
  expect(screen.getByText('2 solutions left out, because so little code proves nothing.')).toBeDefined();
});

test('a candidate reads about the comparison before the clock starts', async () => {
  const api = attemptApi({ ...ATTEMPT, comparesSolutions: true }, { 'POST attempts/a1/start': () => [200, running(90)] });
  openPage('/attempts/a1');
  const notice = await screen.findByRole('region', { name: 'What the company looks at' });
  expect(notice.textContent).toContain('compared with those of the other candidates');
  expect(notice.textContent).toContain('None of this changes your points');
  await userEvent.click(screen.getByRole('button', { name: 'Start my 90 minutes' }));
  await screen.findByRole('timer');
  expect(api.bodies('POST attempts/a1/start')).toMatchObject([{ knowsOfSimilarity: true, knowsOfWriting: false }]);
});

test('a notice that appeared meanwhile is read first', async () => {
  // The company switched it on while this page was open, so the page has not said a word about it.
  const api = attemptApi(ATTEMPT, {
    'POST attempts/a1/start': ({ body }) =>
      (body as { knowsOfSimilarity: boolean }).knowsOfSimilarity
        ? [200, running(90)]
        : [422, { code: 'attempt.notice_changed', detail: 'Read it again before you start.' }],
  });
  openPage('/attempts/a1');
  const start = await screen.findByRole('button', { name: 'Start my 90 minutes' });
  expect(screen.queryByRole('region', { name: 'What the company looks at' })).toBeNull();
  api.change({ ...ATTEMPT, comparesSolutions: true });
  await userEvent.click(start);

  await screen.findByRole('region', { name: 'What the company looks at' });
  expect(screen.getByRole('alert').textContent).toBe('Read it again before you start.');
  expect(screen.queryByRole('timer')).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Start my 90 minutes' }));
  await waitFor(() => expect(screen.getByRole('timer')).toBeDefined());
  expect(api.bodies('POST attempts/a1/start')).toMatchObject([{ knowsOfSimilarity: false }, { knowsOfSimilarity: true }]);
});

/** The marked lines of an editor, which lives in a shadow root. */
function markedIn(section: HTMLElement): (string | null)[] {
  const { shadowRoot } = [...section.querySelectorAll('div')].find((element) => element.shadowRoot)!;
  return [...shadowRoot!.querySelectorAll('.cm-marked')].map(({ textContent }) => textContent);
}
