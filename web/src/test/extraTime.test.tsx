/** More time for one candidate: how it is given, what the candidate reads, and that nobody who judges reads it. */
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, CandidateInvitation } from '../api/types';
import { describeExtra, minutesWith } from '../domain/extraTime';
import { attemptApi } from './attemptApi';
import { fakeApi, sessionOf } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, NO_CRITERIA } from './samples';

const ASSESSMENT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Published',
  isTimedPerQuestion: false,
  durationMinutes: 50,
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
const INVITED: CandidateInvitation = {
  id: 'i1',
  email: 'nikos@example.com',
  status: 'Open',
  expiresAt: '2027-01-08T16:00:00Z',
  attemptId: null,
  attemptStatus: null,
  deadline: null,
  finishedAt: null,
  minutes: 50,
  extraPercent: 0,
  extraMinutes: 0,
  timeHistory: [],
};
const GIVEN: CandidateInvitation = {
  ...INVITED,
  minutes: 73,
  extraPercent: 25,
  extraMinutes: 10,
  timeHistory: [{ percent: 25, minutes: 10, givenBy: 'Rania', givenAt: '2027-01-02T10:00:00Z' }],
};
const EXTRA = 'PUT assessments/a1/invitations/i1/extra-time';

function companyApi(items: CandidateInvitation[], isRefused = false) {
  return fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items, total: items.length }],
    [EXTRA]: () => (isRefused ? [422, { code: 'extra_time.over', detail: 'This attempt is over.' }] : [200, GIVEN]),
  });
}
const open = async (email: string) => userEvent.click(await screen.findByRole('button', { name: `Extra time of ${email}` }));
const write = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });

test('the page calculates like the api: rounded up, and per question', () => {
  expect(minutesWith(ASSESSMENT, { percent: 25, minutes: 10 })).toBe(73);
  const question = { minutes: 5 } as Assessment['questions'][number];
  const perQuestion = { ...ASSESSMENT, isTimedPerQuestion: true, questions: [question, { ...question, minutes: 10 }] };
  // 5 and 2 and 1, and then 10 and 3 and 1.
  expect(minutesWith(perQuestion, { percent: 25, minutes: 1 })).toBe(22);
  expect([describeExtra({ percent: 25, minutes: 1 }, true), describeExtra({ percent: 0, minutes: 0 }, false)]).toEqual([
    '25% and 1 minute per question more',
    'No extra time',
  ]);
});

test('a recruiter gives extra time and sees who gave it', async () => {
  const received = companyApi([INVITED]);
  openPage('/assessments/a1');
  await open('nikos@example.com');
  const save = screen.getByRole<HTMLButtonElement>('button', { name: 'Save the time' });
  expect(save.disabled).toBe(true);
  write('Percent more', '25');
  write('Minutes more', '10');
  expect(screen.getByText('That makes 73 minutes instead of 50.')).toBeDefined();
  await userEvent.click(save);

  expect(await screen.findByText('The time is saved.')).toBeDefined();
  expect(screen.getByText(/^73 minutes/)).toBeDefined();
  const history = within(screen.getByRole('list', { name: 'Who gave extra time' }));
  expect(history.getByText(/^25% and 10 minutes more, set by Rania on 2 January 2027/)).toBeDefined();
  expect(received.find(({ request }) => request === EXTRA)?.body).toEqual({ percent: 25, minutes: 10 });
  await open('nikos@example.com');
  expect(screen.queryByLabelText('Percent more')).toBeNull();
});

test('while the clock runs, the time can only grow, and a refusal is shown', async () => {
  companyApi([{ ...GIVEN, status: 'Accepted', attemptId: 't1', attemptStatus: 'Running', deadline: '2027-01-02T11:00:00Z' }], true);
  openPage('/assessments/a1');
  await open('nikos@example.com');
  expect(screen.getByLabelText<HTMLInputElement>('Percent more').min).toBe('25');
  expect(screen.getByText(/you can only give more/)).toBeDefined();
  write('Minutes more', '20');
  await userEvent.click(screen.getByRole('button', { name: 'Save the time' }));
  expect((await screen.findByRole('alert')).textContent).toBe('This attempt is over.');
});

test('after the end, only the history is left', async () => {
  const over = { status: 'Accepted', attemptId: 't1', attemptStatus: 'Finished' } as const;
  companyApi([
    { ...GIVEN, ...over },
    { ...INVITED, ...over, id: 'i2', email: 'eleni@example.com' },
  ]);
  openPage('/assessments/a1');
  await open('nikos@example.com');
  expect(screen.getByRole('list', { name: 'Who gave extra time' })).toBeDefined();
  expect(screen.queryByLabelText('Percent more')).toBeNull();
  expect(screen.queryByRole('button', { name: 'Extra time of eleni@example.com' })).toBeNull();
});

test('a candidate reads the own time before the start', async () => {
  attemptApi({ ...ATTEMPT, durationMinutes: 113, extraMinutes: 23 });
  openPage('/attempts/a1');
  expect(await screen.findByRole('button', { name: 'Start my 113 minutes' })).toBeDefined();
  expect(screen.getByText('Your time includes 23 extra minutes that Example Software gave to you alone.')).toBeDefined();
});

test('nobody reads about extra time without having any', async () => {
  attemptApi(ATTEMPT);
  openPage('/attempts/a1');
  await waitFor(() => expect(screen.getByRole('button', { name: 'Start my 90 minutes' })).toBeDefined());
  expect(screen.queryByText(/extra minute/)).toBeNull();
});
