/** What people think: criteria, scorecards, private notes and decisions. */
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, AttemptResult, Criterion, Ranking, RankingEntry, Review, ReviewList, Scorecard } from '../api/types';
import { isFarApart, movedUp, namesOf, shareOf } from '../domain/reviews';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { NO_CRITERIA, NO_REVIEW } from './samples';

const CRITERIA: Criterion[] = [
  { id: 'c1', name: 'Design', weight: 30, hint: 'Would you maintain it?' },
  { id: 'c2', name: 'Communication', weight: 10, hint: null },
];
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
  deletesAt: null,
  startedAt: '2027-01-01T10:00:00Z',
  endsAt: '2027-01-01T10:10:30Z',
  timeUsed: 18,
  knowsOfEvents: false,
  knowsOfWriting: false,
  skills: [],
  questions: [],
};
const HIDDEN: Scorecard = {
  recruiterName: 'Iris',
  isAbstention: false,
  handedInAt: '2027-01-02T10:00:00Z',
  changedAt: null,
  average: null,
  comment: null,
  grades: null,
};
const WAITING: Review = { ...NO_REVIEW, criteria: CRITERIA, others: [HIDDEN] };
const OPEN: Review = {
  ...WAITING,
  showsOthers: true,
  own: { ...HIDDEN, recruiterName: 'Rania', average: 5, comment: 'Short and readable', grades: [5, null] },
  others: [
    { ...HIDDEN, average: 2.75, comment: 'Hard to follow', grades: [3, 2], changedAt: '2027-01-03T10:00:00Z' },
    { ...HIDDEN, recruiterName: 'Nikos', isAbstention: true, grades: [null, null] },
  ],
  team: {
    count: 2,
    average: 3.5,
    criteria: [
      { count: 2, average: 4, lowest: 3, highest: 5 },
      { count: 1, average: 2, lowest: 2, highest: 2 },
    ],
  },
};

function recruiterApi(answers: Answers) {
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'GET results/t1': () => [200, RESULT],
    'GET results/t1/review': () => [200, WAITING],
    ...answers,
  });
  return () =>
    received.filter(({ request }) => !request.startsWith('GET') && !request.includes('auth/')).map(({ request, body }) => [request, body]);
}
const click = (role: 'button' | 'radio', name: string | RegExp) => screen.findByRole(role, { name }).then((it) => userEvent.click(it));
const type = async (label: string, value: string) => fireEvent.change(await screen.findByLabelText(label), { target: { value } });
/** A grade of one criterion. */
const grade = (criterion: string, value: string) =>
  userEvent.click(within(screen.getByRole('group', { name: criterion })).getByRole('radio', { name: value }));

test('weights become shares, and only a real distance is far apart', () => {
  expect([shareOf(30, [30, 10]), shareOf(1, [1, 1, 1]), shareOf(5, [5, 0])]).toEqual([75, 33, null]);
  expect(movedUp(['a', 'b', 'c'], 2)).toEqual(['a', 'c', 'b']);
  expect([isFarApart(3, 5, 5), isFarApart(4, 5, 5), isFarApart(1, 5, 10), isFarApart(1, 6, 10), isFarApart(null, null, 5)]).toEqual([
    true, false, false, true, false,
  ]);
  expect([namesOf([]), namesOf(['Iris']), namesOf(['Iris', 'Nikos', 'Rania'])]).toEqual(['', 'Iris', 'Iris, Nikos and Rania']);
});

test('a company writes its criteria, from an example or from nothing', async () => {
  const sent = recruiterApi({
    'PUT assessments/a1/criteria': ({ body }) => {
      const { criteria, highestGrade } = body as Pick<Assessment, 'criteria' | 'highestGrade'>;
      return [200, { ...ASSESSMENT, stamp: 'stamp-2', highestGrade, criteria: criteria.map((it, id) => ({ ...it, id: `c${id}` })) }];
    },
  });
  openPage('/assessments/a1');
  await click('button', 'Start with an example');
  // Without a change there would be nothing to save, but the example is one.
  await click('button', 'Remove criterion 2');
  await click('button', 'Move criterion 2 up');
  await click('button', 'Add a criterion');
  await type('Criterion 3', ' Teamwork ');
  await type('Weight 3', '40');
  expect(screen.getByText('Counts 20%.')).toBeDefined();
  await type('Best grade', '10');
  await click('button', 'Save the criteria');
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Save the criteria' })).toBeNull());
  expect(sent()).toEqual([
    [
      'PUT assessments/a1/criteria',
      {
        stamp: 'stamp-1',
        highestGrade: 10,
        criteria: [
          { name: 'Communication', weight: 20, hint: expect.stringContaining('explain') as string },
          { name: 'Readable code', weight: 40, hint: expect.stringContaining('maintain') as string },
          { name: 'Teamwork', weight: 40, hint: null },
        ],
      },
    ],
  ]);
  // The text is the one of the api now.
  expect((await screen.findByLabelText<HTMLInputElement>('Criterion 3')).value).toBe('Teamwork');
});

test('fixed criteria can only be read, and a late change says why', async () => {
  let answer: Partial<Assessment> = { criteria: CRITERIA };
  recruiterApi({
    'GET assessments/a1': () => [200, { ...ASSESSMENT, ...answer }],
    'PUT assessments/a1/criteria': () => [422, { code: 'criterion.fixed', detail: 'The first scorecard is there.' }],
  });
  openPage('/assessments/a1');
  await type('Weight 1', '50');
  await click('button', 'Save the criteria');
  expect((await screen.findByRole('alert')).textContent).toBe('The first scorecard is there.');
  answer = { criteria: CRITERIA, areCriteriaFixed: true };
  await click('button', 'Show the latest state');
  expect(await screen.findByText('75%')).toBeDefined();
  expect(screen.queryByLabelText('Weight 1')).toBeNull();
});

test('the others stay hidden until somebody hands in', async () => {
  const sent = recruiterApi({ 'PUT results/t1/review/scorecard': () => [200, OPEN] });
  openPage('/assessments/a1/results/t1');
  expect(await screen.findByText(/^Iris has handed in already/)).toBeDefined();
  expect(screen.queryByRole('table')).toBeNull();
  const send = screen.getByRole<HTMLButtonElement>('button', { name: 'Hand in' });
  expect(send.disabled).toBe(true);
  await grade('Design', '5');
  await grade('Communication', '2');
  // Not sure after all, so this one stays without a grade.
  await grade('Communication', 'No grade');
  await type('Comment', ' Short and readable ');
  await userEvent.click(send);

  expect(await screen.findByText(/You see the others now/)).toBeDefined();
  expect(sent()).toEqual([
    ['PUT results/t1/review/scorecard', { stamp: 'stamp-1', comment: 'Short and readable', grades: [{ criterionId: 'c1', value: 5 }] }],
  ]);
  const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1);
  expect(rows.map((row) => within(row).getAllByRole('cell').map(({ textContent }) => textContent))).toEqual([
    ['4', '5', '3'],
    ['2', 'none', '2'],
    ['3.5', '5', '2.75'],
  ]);
  expect(screen.getByText('Far apart, from 3 to 5. Talk about it.')).toBeDefined();
  expect(screen.getByText(/changed on 3 January 2027 at .* after reading the others/)).toBeDefined();
  expect(screen.getByText('Without grades, only reading: Nikos.')).toBeDefined();
});

test('two first scorecards at the same moment both arrive', async () => {
  let stamp = 'stamp-1';
  let refusals = 0;
  const sent = recruiterApi({
    'GET results/t1/review': () => [200, { ...WAITING, stamp }],
    'PUT results/t1/review/scorecard': () =>
      refusals-- > 0 ? [409, { code: 'conflict', detail: 'Somebody else was faster.' }] : [200, OPEN],
  });
  const page = openPage('/assessments/a1/results/t1');
  await screen.findByRole('group', { name: 'Design' });
  await grade('Design', '5');
  // The criteria are still the same, so the page sends it again by itself.
  refusals = 1;
  await click('button', 'Hand in');
  await screen.findByText(/You see the others now/);
  expect(sent()).toHaveLength(2);
  page.unmount();

  // Other criteria are another question, so the person has to look first.
  openPage('/assessments/a1/results/t1');
  await screen.findByRole('group', { name: 'Design' });
  await grade('Design', '5');
  refusals = 1;
  stamp = 'stamp-2';
  await click('button', 'Hand in');
  expect((await screen.findByRole('alert')).textContent).toBe('Somebody else was faster.');
  expect(sent()).toHaveLength(3);
  await click('button', 'Show the latest state');
  await waitFor(() => expect(screen.queryByRole('alert')).toBeNull());
});

test('somebody reads without judging, and changes nothing after a decision', async () => {
  const decided: Review = {
    ...WAITING,
    decisions: [{ outcome: 'Rejected', reason: 'Too slow', decidedBy: 'Iris', decidedAt: '2027-01-04T10:00:00Z' }],
  };
  const sent = recruiterApi({
    'GET results/t1/review': () => [200, decided],
    'POST results/t1/review/abstention': () => [200, { ...OPEN, own: { ...HIDDEN, isAbstention: true }, decisions: decided.decisions }],
  });
  openPage('/assessments/a1/results/t1');
  expect(await screen.findByText(/Iris gave grades before it/)).toBeDefined();
  expect(screen.queryByRole('form', { name: 'Your scorecard' })).toBeNull();
  await click('button', 'Only read the others');
  await click('button', 'Show me the scorecards');
  expect(await screen.findByText('Hard to follow')).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Change my scorecard' })).toBeNull();
  expect(sent()).toEqual([['POST results/t1/review/abstention', undefined]]);
});

test('a decision needs a choice and a reason, and the earlier one stays', async () => {
  const first = { outcome: 'OnHold', reason: 'One more talk', decidedBy: 'Iris', decidedAt: '2027-01-04T10:00:00Z' } as const;
  const sent = recruiterApi({
    'GET results/t1/review': () => [200, { ...OPEN, decisions: [first] }],
    'POST results/t1/review/decisions': ({ body }) => [
      200,
      { ...OPEN, decisions: [{ ...first, ...(body as object), decidedBy: 'Rania' }, first] },
    ],
  });
  openPage('/assessments/a1/results/t1');
  const part = within(await screen.findByRole('region', { name: 'Decision' }));
  await userEvent.click(part.getByRole('button', { name: 'Decide again' }));
  const save = part.getByRole<HTMLButtonElement>('button', { name: 'Save the decision' });
  await type('Reason', 'Convincing talk');
  // Nothing is chosen for the person.
  expect(save.disabled).toBe(true);
  await userEvent.click(part.getByRole('radio', { name: 'Accepted' }));
  await userEvent.click(save);
  expect(await part.findByText('Earlier decisions')).toBeDefined();
  expect(part.getByRole('listitem').textContent).toContain('One more talk');
  expect(sent()).toEqual([['POST results/t1/review/decisions', { seen: 1, outcome: 'Accepted', reason: 'Convincing talk' }]]);
  // The own scorecard is closed now.
  expect(screen.queryByRole('button', { name: 'Change my scorecard' })).toBeNull();
});

test('while the time runs, there is only the private note', async () => {
  const sent = recruiterApi({
    'GET results/t1': () => [200, { ...RESULT, status: 'Running' }],
    'GET results/t1/review': () => [200, { ...WAITING, others: [], note: 'Asks good questions' }],
    'PUT results/t1/review/note': () => [204],
  });
  openPage('/assessments/a1/results/t1');
  const note = await screen.findByLabelText<HTMLTextAreaElement>('Private note');
  expect(note.value).toBe('Asks good questions');
  expect(screen.queryByRole('button', { name: 'Decide' })).toBeNull();
  expect(screen.queryByRole('form', { name: 'Your scorecard' })).toBeNull();
  await type('Private note', '');
  await click('button', 'Save the note');
  expect(await screen.findByText('The note is deleted.')).toBeDefined();
  expect(sent()).toEqual([['PUT results/t1/review/note', { text: '' }]]);
});

test('the ranking and the comparison show the team and the decision', async () => {
  const entry: RankingEntry = {
    attemptId: 't1',
    candidateName: 'Eleni',
    candidateEmail: 'eleni@example.com',
    status: 'Finished',
    startedAt: '2027-01-01T10:00:00Z',
    score: 20,
    isFinal: true,
    deletesAt: null,
    betterThan: 100,
    questionScores: [],
    skillScores: [],
  };
  const ranking: Ranking = {
    assessmentTitle: 'Junior backend developer',
    totalPoints: 25,
    isFinal: true,
    countedCandidates: 0,
    questions: [],
    skills: [],
    candidates: [entry, { ...entry, attemptId: 't2', candidateName: 'Nikos' }, { ...entry, attemptId: 't3', candidateName: 'Maria' }],
  };
  const reviews: ReviewList = {
    highestGrade: 5,
    hasCriteria: true,
    candidates: [
      { attemptId: 't1', scorecardCount: 2, hasOwn: true, average: 3.5, outcome: 'OnHold' },
      { attemptId: 't2', scorecardCount: 1, hasOwn: false, average: null, outcome: null },
      { attemptId: 't3', scorecardCount: 0, hasOwn: false, average: null, outcome: null },
    ],
  };
  recruiterApi({
    'GET assessments/a1/results': () => [200, ranking],
    'GET assessments/a1/reviews': () => [200, reviews],
    'GET results/t2': () => [200, RESULT],
  });
  const page = openPage('/assessments/a1/results');
  const rows = within((await screen.findAllByRole('table'))[0]!).getAllByRole('row').slice(1);
  expect(rows.map((row) => within(row).getAllByRole('cell').slice(3).map(({ textContent }) => textContent))).toEqual([
    ['3.5 2 opinions', 'On hold'],
    ['1 opinion, hidden', ''],
    ['', ''],
  ]);
  page.unmount();

  openPage('/assessments/a1/compare');
  const row = async (name: string) =>
    within(await screen.findByRole('row', { name: new RegExp(`^${name}`) })).getAllByRole('cell').map(({ textContent }) => textContent);
  expect(await row('Team, of 5')).toEqual(['3.5 2 opinions', ' 1 opinion, hidden']);
  expect(await row('Decision')).toEqual(['On hold', 'None yet']);
});
