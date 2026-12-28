/** Deleting the data of candidates: the setting, the promise to the candidate, and the button. */
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, AttemptResult, Ranking } from '../api/types';
import { soonDeleted } from '../domain/retention';
import { attemptApi } from './attemptApi';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, NO_CRITERIA, NO_REVIEW, NO_REVIEWS, running } from './samples';

const DAY_MS = 86_400_000;
const inDays = (days: number) => new Date(Date.now() + days * DAY_MS).toISOString();

const ASSESSMENT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Published',
  isTimedPerQuestion: false,
  durationMinutes: 60,
  totalPoints: 25,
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
const RESULT: AttemptResult = {
  candidateName: 'Eleni',
  candidateEmail: 'eleni@example.com',
  assessmentTitle: 'Junior backend developer',
  status: 'Finished',
  score: 20,
  totalPoints: 25,
  isFinal: true,
  deletesAt: '2027-03-02T12:00:00Z',
  startedAt: '2027-01-01T10:00:00Z',
  endsAt: '2027-01-01T10:10:30Z',
  timeUsed: 18,
  knowsOfEvents: false,
  knowsOfWriting: false,
  skills: [],
  questions: [],
};
const RANKING: Ranking = {
  assessmentTitle: 'Junior backend developer',
  totalPoints: 25,
  isFinal: true,
  countedCandidates: 0,
  questions: [],
  skills: [],
  candidates: [],
};
const REMOVE = 'DELETE results/t1';

const recruiterApi = (more: Answers = {}) =>
  fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'GET assessments/a1/results': () => [200, RANKING],
    'GET assessments/a1/reviews': () => [200, NO_REVIEWS],
    'GET results/t1': () => [200, RESULT],
    'GET results/t1/review': () => [200, NO_REVIEW],
    ...more,
  });

test('only what goes within two weeks is soon, and the first one counts', () => {
  const now = Date.parse('2027-01-01T00:00:00Z');
  const at = (deletesAt: string | null) => ({ deletesAt });
  expect(soonDeleted([at(null), at('2027-01-15T00:00:00Z')], now)).toBeNull();
  // The api writes a moment with or without parts of a second, so the text alone has no order.
  expect(soonDeleted([at('2027-01-14T10:00:00.5Z'), at('2027-01-14T10:00:00Z'), at('2027-02-01T00:00:00Z')], now)).toEqual({
    amount: 2,
    first: '2027-01-14T10:00:00Z',
  });
});

test('a company decides after how many days everything goes', async () => {
  const received = recruiterApi({
    'PUT assessments/a1/retention': ({ body }) => [
      200,
      { ...ASSESSMENT, deletesAfterDays: (body as { days: number }).days, deletesFrom: inDays(7) },
    ],
  });
  openPage('/assessments/a1');
  const setting = within(await screen.findByRole('region', { name: 'Deleting data' }));
  // Nothing is ever deleted unless somebody wants it.
  const wants = setting.getByRole<HTMLInputElement>('checkbox');
  expect(wants.checked).toBe(false);
  await userEvent.click(wants);
  expect(setting.getByText(/nothing is deleted for a week/)).toBeDefined();
  const days = setting.getByLabelText<HTMLInputElement>('Days after the end');
  expect([days.value, days.min, days.max]).toEqual(['180', '1', '730']);
  await userEvent.clear(days);
  await userEvent.type(days, '30');
  await userEvent.click(setting.getByRole('button', { name: 'Save this setting' }));
  expect(await setting.findByText(/This setting deletes nothing before/)).toBeDefined();
  expect(received.filter(({ request }) => request.startsWith('PUT')).map(({ body }) => body)).toEqual([{ days: 30 }]);
});

test('a candidate reads the promise and starts with exactly that number', async () => {
  const api = attemptApi({ ...ATTEMPT, deletesAfterDays: 30 }, { 'POST attempts/a1/start': () => [200, running(90)] });
  openPage('/attempts/a1');
  expect(await screen.findByText('Everything about this attempt is deleted 30 days after you finish.')).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'Start my 90 minutes' }));
  await waitFor(() => expect(api.bodies('POST attempts/a1/start')).toHaveLength(1));
  expect(api.bodies('POST attempts/a1/start')[0]).toMatchObject({ deletesAfterDays: 30 });
});

test('without a promise the start page says nothing, and afterwards the day is there', async () => {
  attemptApi(ATTEMPT);
  const page = openPage('/attempts/a1');
  await screen.findByRole('button', { name: 'Start my 90 minutes' });
  expect(screen.queryByText(/is deleted/)).toBeNull();
  page.unmount();

  attemptApi({
    ...ATTEMPT,
    status: 'Finished',
    canStart: false,
    startedAt: '2027-01-01T10:00:00Z',
    finishedAt: '2027-01-01T11:00:00Z',
    deletesAt: '2027-01-31T12:00:00Z',
  });
  openPage('/attempts/a1');
  expect(await screen.findByText('Everything about this attempt is deleted by 31 January 2027.')).toBeDefined();
});

test('the ranking warns in time', async () => {
  const candidate = {
    attemptId: 't1',
    candidateName: 'Eleni',
    candidateEmail: 'eleni@example.com',
    status: 'Finished' as const,
    startedAt: '2027-01-01T10:00:00Z',
    score: 20,
    isFinal: true,
    betterThan: null,
    deletesAt: inDays(3),
    questionScores: [],
    skillScores: [],
  };
  let candidates = [candidate];
  recruiterApi({ 'GET assessments/a1/results': () => [200, { ...RANKING, candidates }] });
  openPage('/assessments/a1/results');
  expect(await screen.findByText(/^1 candidate is deleted on/)).toBeDefined();
  candidates = [candidate, { ...candidate, attemptId: 't2' }, { ...candidate, attemptId: 't3', deletesAt: inDays(60) }];
  await userEvent.click(screen.getByRole('button', { name: 'Refresh' }));
  expect(await screen.findByText(/^2 candidates are deleted within the next two weeks, the first one on/)).toBeDefined();
});

test('deleting a candidate takes two clicks and leads back to the ranking', async () => {
  const received = recruiterApi({ [REMOVE]: () => [204] });
  openPage('/assessments/a1/results/t1');
  const part = within(await screen.findByRole('region', { name: 'Deleting' }));
  expect(part.getByText(/is deleted on 2 March 2027/)).toBeDefined();
  await userEvent.click(part.getByRole('button', { name: 'Delete this candidate' }));
  expect(received.some(({ request }) => request === REMOVE)).toBe(false);
  await userEvent.click(part.getByRole('button', { name: 'Delete everything now' }));
  expect(await screen.findByRole('heading', { level: 1, name: /Junior backend developer|Results/ })).toBeDefined();
  expect(received.filter(({ request }) => request === REMOVE)).toHaveLength(1);
  expect(screen.queryByRole('region', { name: 'Deleting' })).toBeNull();
});

test('what the api refuses stays readable, and nobody deletes a running attempt', async () => {
  recruiterApi({ [REMOVE]: () => [422, { code: 'attempt.judging', detail: 'An answer is still being judged.' }] });
  const page = openPage('/assessments/a1/results/t1');
  await userEvent.click(await screen.findByRole('button', { name: 'Delete this candidate' }));
  await userEvent.click(screen.getByRole('button', { name: 'Delete everything now' }));
  expect((await screen.findByRole('alert')).textContent).toBe('An answer is still being judged.');
  page.unmount();

  recruiterApi({ 'GET results/t1': () => [200, { ...RESULT, status: 'Running', deletesAt: null }] });
  openPage('/assessments/a1/results/t1');
  expect(await screen.findByText(/While the time runs, nobody can delete the candidate/)).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Delete this candidate' })).toBeNull();
});
