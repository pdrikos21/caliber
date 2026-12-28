/** A wrong test that is left out after the fact: the numbers before the decision, the reason, and what candidates read. */
import { fireEvent, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { QuestionTests, TestEffect } from '../api/types';
import { attemptApi } from './attemptApi';
import { fakeApi, sessionOf } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, CHOICE, PROGRAM } from './samples';

const PATH = 'assessments/a1/questions/q1/tests';
const PAGE = `/${PATH}`;
const REASON = 'The expected output has a typing mistake.';
const FIRST = { id: 't1', position: 1, isHidden: false, weight: 1, isLeftOut: false, passed: 2, judged: 3 };
const SECOND = { ...FIRST, id: 't2', position: 2, isHidden: true, weight: 2, passed: 0 };
const EFFECT: TestEffect = {
  stamp: 'stamp-1',
  changes: [
    { attemptId: 'n', candidateName: 'Nikos', before: 6.67, after: 0, outcome: 'Accepted' },
    { attemptId: 'm', candidateName: 'Maria', before: 3.33, after: 10, outcome: null },
  ],
  unchanged: 1,
};
const FOUND: QuestionTests = {
  assessmentTitle: 'Junior backend developer',
  problemId: 'p1',
  position: 1,
  title: 'Sum and average',
  points: 10,
  tests: [FIRST, SECOND],
  history: [],
  effect: { stamp: 'stamp-1', changes: [], unchanged: 3 },
};
const AFTER: QuestionTests = {
  ...FOUND,
  tests: [FIRST, { ...SECOND, isLeftOut: true }],
  history: [{ position: 2, isLeftOut: true, reason: REASON, changedBy: 'Rania', changedAt: '2027-01-02T10:00:00Z' }],
  effect: { ...EFFECT, stamp: 'stamp-2' },
};

function companyApi(found = FOUND, isLate = false) {
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET assessments/a1': () => [200, { questions: [{ id: 'q1', version: 2 }] }],
    [`GET ${PATH}`]: () => [200, found],
    [`GET ${PATH}/t2/effect?isLeftOut=true`]: () => [200, EFFECT],
    [`GET ${PATH}/t2/effect?isLeftOut=false`]: () => [200, { stamp: 'stamp-2', changes: [], unchanged: 3 }],
    [`PUT ${PATH}/t2`]: () => (isLate ? [409, { code: 'conflict', detail: 'Somebody else was faster.' }] : [200, AFTER]),
    'GET problems/p1/versions/2': () => [
      200,
      { kind: 'Stdio', tests: [{ input: '1 2\n', expected: '3\n' }, { input: '2 2\n', expected: '5\n' }] },
    ],
  });
  return () => received.filter(({ request }) => request.startsWith('PUT')).map(({ request, body }) => [request, body]);
}
const click = async (name: string) => userEvent.click(await screen.findByRole('button', { name }));
const rowsOf = (table: HTMLElement) => within(table).getAllByRole('row').slice(1).map((row) => row.textContent);

test('whose points change is shown first, and a reason is needed', async () => {
  const sent = companyApi();
  openPage(PAGE);
  expect(await screen.findByText(/0 of 3 submissions passed it/)).toBeDefined();
  // A test that nobody passed is the first one to doubt.
  expect(screen.getAllByText(/read once more whether it is right/)).toHaveLength(1);
  expect(screen.queryByRole('table')).toBeNull();
  await click('Leave test 2 out');
  expect(rowsOf(await screen.findByRole('table'))).toEqual(['Nikos6.670-6.67Accepted', 'Maria3.3310+6.67']);
  expect(screen.getByText(/A decision never changes by itself/).textContent).toContain('1 other candidate keeps the same points');

  const confirm = () => screen.getByRole<HTMLButtonElement>('button', { name: 'Leave it out for everybody' });
  expect(confirm().disabled).toBe(true);
  expect(sent()).toEqual([]);
  fireEvent.change(screen.getByLabelText('Why'), { target: { value: REASON } });
  await userEvent.click(confirm());
  expect(await screen.findByRole('heading', { name: 'What the left out test changed' })).toBeDefined();
  expect(sent()).toEqual([[`PUT ${PATH}/t2`, { stamp: 'stamp-1', isLeftOut: true, reason: REASON }]]);
  expect(screen.getByText(`Test 2 was left out: ${REASON}`, { exact: false }).textContent).toContain('Rania, 2 January 2027');
  expect(rowsOf(screen.getByRole('table'))).toHaveLength(2);
});

test('the last test that counts has to stay, and a left out one can count again', async () => {
  companyApi(AFTER);
  openPage(PAGE);
  await click('Count test 2 again');
  expect(await screen.findByText('The points of all candidates stay the same.')).toBeDefined();
  expect(screen.getByText('It is the only test that still counts, so it has to stay.')).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Leave test 1 out' })).toBeNull();
});

test('somebody who decided with old numbers sees the new ones first', async () => {
  companyApi(FOUND, true);
  openPage(PAGE);
  await click('Leave test 2 out');
  fireEvent.change(await screen.findByLabelText('Why'), { target: { value: REASON } });
  await click('Leave it out for everybody');
  await click('Show the latest state');
  expect(await screen.findByRole('button', { name: 'Leave test 2 out' })).toBeDefined();
  expect(screen.queryByRole('alert')).toBeNull();
});

test('a candidate reads that a test was taken out, and keeps the numbers of the others', async () => {
  const question = { ...PROGRAM, visibleTests: [{ position: 2, input: '2 2\n', expected: '4\n' }], leftOutTests: 1 };
  attemptApi({ ...ATTEMPT, status: 'Running' }, { 'GET attempts/a1/questions': () => [200, [question, CHOICE]] });
  openPage('/attempts/a1/questions/1');
  expect(await screen.findByText('The company has taken 1 test out, because it was wrong. It counts for nobody.')).toBeDefined();
  expect(screen.getByText('Input 2')).toBeDefined();
});
