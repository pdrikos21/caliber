/** Composing an assessment, publishing it and inviting candidates, as a recruiter does it. */
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, AssessmentQuestion, CandidateInvitation, CatalogueLanguage } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { NO_CRITERIA } from './samples';

const LANGUAGES: CatalogueLanguage[] = [
  { id: 'l1', key: 'cpp', timeMultiplier: 1, displayName: 'C++', version: 'C++20, GCC 14', kind: 'Stdio', isEnabled: true },
  { id: 'l2', key: 'python', timeMultiplier: 3, displayName: 'Python', version: '3.14', kind: 'Stdio', isEnabled: true },
  { id: 'l3', key: 'sql', timeMultiplier: 2, displayName: 'SQLite', version: '3', kind: 'Sql', isEnabled: true },
];

const FIRST: AssessmentQuestion = {
  id: 'q1',
  problemId: 'p1',
  position: 1,
  points: 10,
  minutes: null,
  languageIds: [],
  skills: [],
  title: 'Sum and average',
  kind: 'Stdio',
  difficulty: 'Easy',
  version: 1,
  newestVersion: 1,
  leftOutTests: 0,
};
const SECOND: AssessmentQuestion = {
  ...FIRST,
  id: 'q2',
  problemId: 'p2',
  position: 2,
  points: 5,
  minutes: 2,
  title: 'The power cut',
  kind: 'MultipleChoice',
};

/** A draft with a time per question. The first question has none yet. */
const DRAFT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Draft',
  isTimedPerQuestion: true,
  durationMinutes: 2,
  totalPoints: 15,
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
  questions: [FIRST, SECOND],
};
const READY: Assessment = { ...DRAFT, isTimedPerQuestion: false, durationMinutes: 60 };
const PUBLISHED: Assessment = { ...READY, status: 'Published' };

const INVITED: CandidateInvitation = {
  id: 'i1',
  email: 'nikos@example.com',
  status: 'Open',
  expiresAt: '2027-01-08T16:00:00Z',
  attemptId: null,
  attemptStatus: null,
  deadline: null,
  finishedAt: null,
  minutes: 60,
  extraPercent: 0,
  extraMinutes: 0,
  timeHistory: [],
};
const INVITATIONS = 'assessments/a1/invitations';
const LIST = `GET ${INVITATIONS}?size=20&page=1`;

/** An api with one assessment. */
function recruiterApi(assessment: Assessment, more: Answers = {}) {
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, LANGUAGES],
    'GET assessments/a1': () => [200, assessment],
    [LIST]: () => [200, { items: [], total: 0 }],
    ...more,
  });
  /** Everything that changes something. */
  return () =>
    received
      .filter(({ request }) => !request.startsWith('GET') && !request.includes('auth/'))
      .map(({ request, body }) => (body === undefined ? [request] : [request, body]));
}

const heading = (name: string) => screen.findByRole('heading', { level: 1, name });
const click = async (role: 'button' | 'link' | 'radio' | 'checkbox', name: string | RegExp) =>
  userEvent.click(await screen.findByRole(role, { name }));
const write = (name: string, value: string) => fireEvent.change(screen.getByLabelText(name), { target: { value } });

test('a new assessment gets one time for everything and some languages', async () => {
  const sent = recruiterApi(DRAFT, { 'POST assessments': () => [201, DRAFT] });
  openPage('/assessments/new');
  await heading('New assessment');
  // SQL is not a language for programs, so there is nothing to choose.
  expect(screen.getAllByRole('checkbox')).toHaveLength(2);
  write('Title', 'Junior backend developer');
  write('Minutes', '45');
  await click('checkbox', /C\+\+/);
  await click('button', 'Create draft');
  await heading('Junior backend developer');
  expect(sent()).toEqual([
    ['POST assessments', { title: 'Junior backend developer', durationMinutes: 45, languageIds: ['l2'] }],
  ]);
});

test('a draft changes to a time per question, and every language stays "every language"', async () => {
  const sent = recruiterApi(READY, { 'PUT assessments/a1': () => [200, DRAFT] });
  openPage('/assessments/a1/settings');
  await heading('Change "Junior backend developer"');
  await click('radio', /A time for each question/);
  expect(screen.queryByLabelText('Minutes')).toBeNull();

  // Without any language, nobody could answer a program question.
  await click('checkbox', /C\+\+/);
  await click('checkbox', /Python/);
  expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Save' }).disabled).toBe(true);
  await click('checkbox', /C\+\+/);
  await click('checkbox', /Python/);
  await click('button', 'Save');
  await heading('Junior backend developer');
  expect(sent()).toEqual([
    ['PUT assessments/a1', { title: 'Junior backend developer', durationMinutes: null, languageIds: [], stamp: 'stamp-1' }],
  ]);
});

test('questions are added with points and minutes', async () => {
  const added = { id: 'p9', title: 'Two date formats', kind: 'Stdio', difficulty: 'Hard', isPublic: true, version: 1, skills: ['Testing'] };
  const items = [added, { ...added, id: 'p1', title: 'Sum and average' }, { ...added, id: 'p8', title: 'Joins', kind: 'Sql' }];
  const grown = { ...DRAFT, totalPoints: 35, questions: [...DRAFT.questions, { ...FIRST, id: 'q3', problemId: 'p9' }] };
  const sent = recruiterApi(DRAFT, {
    'GET problems?size=20&page=1': () => [200, { items, total: 3 }],
    'POST assessments/a1/questions': () => [200, grown],
  });
  openPage('/assessments/a1/add');
  await screen.findByRole('link', { name: 'Two date formats' });
  // One is in already.
  expect(screen.getByText('Added')).toBeDefined();
  expect(screen.getByRole('button', { name: 'Add Joins' })).toBeDefined();

  // The browser refuses a number that the api would refuse as well.
  write('Points', '0');
  await click('button', 'Add Two date formats');
  expect(sent()).toEqual([]);
  write('Points', '20');
  write('Minutes', '15');
  await click('button', 'Add Two date formats');
  await waitFor(() => expect(screen.getAllByText('Added')).toHaveLength(2));
  expect(sent()).toEqual([['POST assessments/a1/questions', { problemId: 'p9', points: 20, minutes: 15 }]]);
  expect(screen.getByRole('status').textContent).toContain('3 questions, 35 points');
});

test('points, time and languages of one question change in place', async () => {
  const changed = { ...FIRST, points: 25, minutes: 12, languageIds: ['l2'] };
  const sent = recruiterApi(DRAFT, {
    'GET problems/p1/versions/1': () => [200, { languageIds: ['l1', 'l2'] }],
    'PUT assessments/a1/questions/q1': () => [200, { ...DRAFT, durationMinutes: 14, questions: [changed, SECOND] }],
  });
  openPage('/assessments/a1');
  await heading('Junior backend developer');
  expect(screen.getByText('Question 1 needs a time of its own.')).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Publish' })).toBeNull();

  await click('button', 'Change question 1');
  await click('checkbox', /C\+\+/);
  write('Points', '25');
  write('Minutes', '12');
  await click('button', 'Save');
  expect(await screen.findByText('Program, easy, only in Python')).toBeDefined();
  expect(screen.queryByRole('form')).toBeNull();
  expect(screen.getByRole('button', { name: 'Publish' })).toBeDefined();
  expect(sent()).toEqual([
    ['PUT assessments/a1/questions/q1', { points: 25, minutes: 12, languageIds: ['l2'] }],
  ]);
});

test('a question whose languages the assessment excludes is named', async () => {
  recruiterApi({ ...READY, languageIds: ['l1'], questions: [{ ...FIRST, languageIds: ['l2'] }, SECOND] });
  openPage('/assessments/a1');
  expect(await screen.findByText(/Question 1 has no language left/)).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Publish' })).toBeNull();
});

test('questions move and go, and a refusal stands at its question', async () => {
  const swapped = [{ ...SECOND, position: 1 }, { ...FIRST, position: 2 }];
  const sent = recruiterApi(READY, {
    'PUT assessments/a1/questions/q2/position': () => [200, { ...READY, questions: swapped }],
    'DELETE assessments/a1/questions/q1': () => [422, { code: 'assessment.not_draft', detail: 'A published assessment cannot change.' }],
  });
  openPage('/assessments/a1');
  await heading('Junior backend developer');
  const titles = () => screen.getAllByRole('heading', { level: 3 }).map(({ textContent }) => textContent);
  expect(titles()).toEqual(['1. Sum and average', '2. The power cut']);
  await click('button', 'Move question 2 up');
  await waitFor(() => expect(titles()).toEqual(['1. The power cut', '2. Sum and average']));

  await click('button', 'Remove question 2');
  const message = await screen.findByRole('alert');
  expect(message.textContent).toBe('A published assessment cannot change.');
  expect(within(message.closest('li')!).getByText('Sum and average')).toBeDefined();
  expect(sent()).toEqual([
    ['PUT assessments/a1/questions/q2/position', { position: 1 }],
    ['DELETE assessments/a1/questions/q1'],
  ]);
});

test('publishing takes two clicks and names the state on the screen', async () => {
  const sent = recruiterApi(READY, { 'POST assessments/a1/publish': () => [200, PUBLISHED] });
  openPage('/assessments/a1');
  await click('button', 'Publish');
  await click('button', 'Not now');
  expect(sent()).toEqual([]);
  await click('button', 'Publish');
  await click('button', 'Publish it now');
  expect(await screen.findByText('Nobody is invited yet.')).toBeDefined();
  expect(screen.getByText('Open to candidates')).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Change question 1' })).toBeNull();
  expect(sent()).toEqual([['POST assessments/a1/publish', { stamp: 'stamp-1' }]]);
});

test('a draft that a colleague changed is shown again before it is published', async () => {
  let current = READY;
  recruiterApi(READY, {
    'GET assessments/a1': () => [200, current],
    'POST assessments/a1/publish': () => [409, { code: 'conflict', detail: 'Somebody else was faster.' }],
  });
  openPage('/assessments/a1');
  await click('button', 'Publish');
  current = { ...READY, questions: [{ ...FIRST, title: 'Another question' }] };
  await click('button', 'Publish it now');
  expect((await screen.findByRole('alert')).textContent).toBe('Somebody else was faster.');
  await click('button', 'Show the latest state');
  expect(await screen.findByRole('link', { name: 'Another question' })).toBeDefined();
});

test('an invitation shows its link once, and withdrawing takes the link away', async () => {
  let invitations: CandidateInvitation[] = [];
  const sent = recruiterApi(PUBLISHED, {
    [LIST]: () => [200, { items: invitations, total: invitations.length }],
    [`POST ${INVITATIONS}`]: () => {
      invitations = [INVITED];
      return [201, { invitation: INVITED, token: 'secret' }];
    },
    [`DELETE ${INVITATIONS}/i1`]: () => {
      invitations = [{ ...INVITED, status: 'Revoked' }];
      return [204];
    },
  });
  openPage('/assessments/a1');
  await screen.findByText('Nobody is invited yet.');
  write('Email of the candidate', 'nikos@example.com');
  write('Days to start', '14');
  await click('button', 'Create link');

  const link = await screen.findByLabelText<HTMLInputElement>('Link for nikos@example.com');
  expect(link.value).toBe(`${window.location.origin}/invitation#secret`);
  // The test browser has no clipboard. This call brings one along.
  userEvent.setup();
  fireEvent.click(screen.getByRole('button', { name: 'Copy' }));
  expect(await screen.findByText('Copied.')).toBeDefined();
  expect(await navigator.clipboard.readText()).toBe(link.value);

  await click('button', 'Withdraw the invitation of nikos@example.com');
  expect(await screen.findByText('Withdrawn')).toBeDefined();
  expect(screen.queryByLabelText('Link for nikos@example.com')).toBeNull();
  expect(sent()).toEqual([
    [`POST ${INVITATIONS}`, { email: 'nikos@example.com', validDays: 14 }],
    [`DELETE ${INVITATIONS}/i1`],
  ]);
});

test('the list says how far each candidate is', async () => {
  const items: CandidateInvitation[] = [
    INVITED,
    { ...INVITED, id: 'i2', email: 'b@example.com', status: 'Accepted', attemptStatus: 'Waiting' },
    { ...INVITED, id: 'i3', email: 'c@example.com', status: 'Accepted', attemptStatus: 'Running', deadline: '2027-01-02T10:00:00Z' },
    { ...INVITED, id: 'i4', email: 'd@example.com', status: 'Accepted', attemptStatus: 'Finished', finishedAt: '2027-01-02T09:00:00Z' },
    { ...INVITED, id: 'i5', email: 'e@example.com', status: 'Accepted', attemptStatus: 'Missed' },
    { ...INVITED, id: 'i6', email: 'f@example.com', status: 'Expired' },
    { ...INVITED, id: 'i7', email: 'g@example.com', status: 'Revoked' },
  ];
  recruiterApi({ ...PUBLISHED, status: 'Closed' }, { [LIST]: () => [200, { items, total: 7 }] });
  openPage('/assessments/a1');
  await screen.findByText('b@example.com');
  const rows = screen.getAllByRole('row').slice(1);
  expect(rows.map((row) => within(row).getAllByRole('cell')[0]!.textContent)).toEqual([
    'Invited',
    'Accepted',
    'In progress',
    'Finished',
    'Missed',
    'Link expired',
    'Withdrawn',
  ]);
  // Only a link that still works can be withdrawn, and a closed assessment invites nobody.
  expect(screen.getAllByRole('button', { name: /^Withdraw/ })).toHaveLength(1);
  expect(screen.queryByLabelText('Email of the candidate')).toBeNull();
});
