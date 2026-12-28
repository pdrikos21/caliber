/** The report about one candidate, which the browser prints or saves as a PDF. */
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, test, vi } from 'vitest';

import type { AttemptResult, QuestionResult, Ranking, RankingEntry, Review, Scorecard, SubmittedCode } from '../api/types';
import { linesOf } from '../components/codeLook';
import { partsOf, switched, withoutOf } from '../domain/report';
import { applyTheme, printInLight } from '../theme/theme';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { NO_REVIEW } from './samples';

const QUESTION: QuestionResult = {
  id: 'q1',
  position: 1,
  title: 'Sum and average',
  kind: 'Stdio',
  points: 20,
  score: 15,
  isChoiceRight: null,
  chosenOption: null,
  leftOutTests: 0,
  skills: ['Loops'],
  submissions: [
    // The newest one has fewer points, so the older one counts.
    { id: 's2', languageId: 'l2', status: 'Completed', submittedAt: '2027-01-01T10:06:00Z', verdict: 'WrongAnswer', score: 5, failureCode: null },
    { id: 's1', languageId: 'l2', status: 'Completed', submittedAt: '2027-01-01T10:05:00Z', verdict: 'WrongAnswer', score: 15, failureCode: null },
  ],
};
const RESULT: AttemptResult = {
  candidateName: 'Eleni',
  candidateEmail: 'eleni@example.com',
  assessmentTitle: 'Junior backend developer',
  status: 'Finished',
  score: 15,
  totalPoints: 30,
  isFinal: true,
  deletesAt: null,
  startedAt: '2027-01-01T10:00:00Z',
  endsAt: '2027-01-01T10:10:30Z',
  timeUsed: 18,
  knowsOfEvents: false,
  knowsOfWriting: false,
  skills: [{ name: 'Loops', points: 20, score: 15 }],
  questions: [
    QUESTION,
    { ...QUESTION, id: 'q2', position: 2, title: 'The power cut', kind: 'MultipleChoice', points: 5, score: 0, chosenOption: 'Isolation', isChoiceRight: false, submissions: [] },
    { ...QUESTION, id: 'q3', position: 3, title: 'Count the primes', points: 5, score: 0, submissions: [] },
  ],
};
const TEST = { isHidden: true, wallTimeMs: 1, cpuTimeMs: 1, peakMemoryKb: 1, isLeftOut: false };
const CODE: SubmittedCode = {
  languageKey: 'python',
  language: 'Python (3.14)',
  timeMultiplier: 3,
  source: 'n = int(input())\n\nprint("done")\n',
  submittedAt: '2027-01-01T10:05:00Z',
  rejudgedAt: null,
  judgedAt: null,
  compileTimeMs: null,
  judgingTimeMs: null,
  tests: [
    { ...TEST, position: 1, verdict: 'Accepted' },
    { ...TEST, position: 2, verdict: 'WrongAnswer' },
  ],
};
const CARD: Scorecard = {
  recruiterName: 'Rania',
  isAbstention: false,
  handedInAt: '2027-01-02T10:00:00Z',
  changedAt: null,
  average: 5,
  comment: 'Short and readable',
  grades: [5],
};
const REVIEW: Review = {
  ...NO_REVIEW,
  criteria: [{ id: 'c1', name: 'Design', weight: 30, hint: null }],
  note: 'For my eyes only',
  showsOthers: true,
  own: CARD,
  others: [{ ...CARD, recruiterName: 'Iris', average: 2, comment: 'Hard to follow', grades: [2] }],
  team: { count: 2, average: 3.5, criteria: [{ count: 2, average: 3.5, lowest: 2, highest: 5 }] },
  decisions: [
    { decidedBy: 'Rania', outcome: 'Accepted', reason: 'A good talk', decidedAt: '2027-01-04T10:00:00Z' },
    { decidedBy: 'Iris', outcome: 'OnHold', reason: 'We talk first', decidedAt: '2027-01-03T10:00:00Z' },
  ],
};
const ENTRY: RankingEntry = {
  attemptId: 't1',
  candidateName: 'Eleni',
  candidateEmail: 'eleni@example.com',
  status: 'Finished',
  startedAt: null,
  score: 15,
  isFinal: true,
  deletesAt: null,
  betterThan: 50,
  questionScores: [],
  skillScores: [],
};
const RANKING: Ranking = {
  assessmentTitle: 'Junior backend developer',
  totalPoints: 30,
  isFinal: true,
  countedCandidates: 0,
  questions: [],
  skills: [],
  candidates: [ENTRY, { ...ENTRY, attemptId: 't2' }, { ...ENTRY, attemptId: 't3' }],
};

/** Opens the report and waits until it is complete. */
async function openReport(answers: Answers = {}, search = '') {
  fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET results/t1': () => [200, RESULT],
    'GET results/t1/review': () => [200, REVIEW],
    'GET assessments/a1/results': () => [200, RANKING],
    'GET results/submissions/s1': () => [200, CODE],
    ...answers,
  });
  openPage(`/assessments/a1/results/t1/report${search}`);
  return screen.findByRole('article', { name: 'Report' });
}
const part = (name: string) => screen.getByRole('checkbox', { name });

afterEach(() => vi.restoreAllMocks());

test('the choice of parts survives in the address, whatever else stands there', () => {
  const all = partsOf(new URLSearchParams());
  expect(withoutOf(all)).toBeNull();
  const fewer = switched(switched(all, 'team'), 'name');
  expect(withoutOf(fewer)).toBe('name,team');
  expect(partsOf(new URLSearchParams({ without: 'name,team,nonsense' }))).toEqual(fewer);
  expect(switched(switched(fewer, 'name'), 'team')).toEqual(all);
});

test('code becomes lines with colours, also in a language that nobody knows', () => {
  const lines = linesOf('python', CODE.source);
  expect(lines.map((line) => line.map(({ text }) => text).join(''))).toEqual(['n = int(input())', '', 'print("done")']);
  expect(lines[2]).toContainEqual({ text: '"done"', look: 'text-literal' });
  // A comment over two lines keeps its colour on both of them.
  expect(linesOf('c', '/* one\r\ntwo */')).toEqual([[{ text: '/* one', look: 'text-muted' }], [{ text: 'two */', look: 'text-muted' }]]);
  expect(linesOf('unknown', 'a\n\nb')).toEqual([[{ text: 'a', look: '' }], [], [{ text: 'b', look: '' }]]);
});

test('a report has everything about a candidate, but never the private note', async () => {
  const report = await openReport();
  const has = (text: string | RegExp) => expect(within(report).getByText(text)).toBeDefined();
  has('Eleni');
  has('points, 50%');
  has('More points than 50% of the 2 other candidates so far.');
  has('A good talk');
  has('Earlier decisions');
  has('Hard to follow');
  has('Far apart, from 2 to 5.');
  // The author reads "You" on other pages. On paper that would be the reader.
  expect(within(report).getByRole('columnheader', { name: 'Rania' })).toBeDefined();
  has('1 of 2 tests passed');
  has('One of 2 submissions');
  expect(within(report).getByRole('group', { name: 'Answer to question 1' }).textContent).toContain('print("done")');
  has('Isolation');
  has('Nothing submitted.');
  expect(document.body.textContent).not.toContain('For my eyes only');
  await waitFor(() => expect(document.title).toBe('Report, Eleni, Junior backend developer'));
});

test('every part can be left out, and the address remembers it', async () => {
  const report = await openReport({}, '?without=team');
  expect(within(report).queryByText('Hard to follow')).toBeNull();
  for (const name of ['Name and email address', 'Compared with the others', 'Points per skill', 'Answers', 'Decision']) {
    await userEvent.click(part(name));
  }
  for (const text of ['Eleni', /eleni@/, /More points than/, 'Loops', 'Sum and average', 'A good talk']) {
    expect(within(report).queryByText(text)).toBeNull();
  }
  await waitFor(() => expect(document.title).toBe('Report, Junior backend developer'));
  await userEvent.click(part('Opinions of the team'));
  expect(within(report).getByText('Hard to follow')).toBeDefined();
});

test('whoever has not handed in a scorecard gets no opinions, also not on paper', async () => {
  const hidden = { ...CARD, recruiterName: 'Iris', average: null, comment: null, grades: null };
  const report = await openReport({
    'GET results/t1/review': () => [200, { ...REVIEW, own: null, others: [hidden], showsOthers: false, team: null }],
  });
  expect(within(report).getByText(/^1 person has given grades. They are not shown/)).toBeDefined();
  expect(within(report).queryByRole('table')).toBeNull();
});

test('without an attempt there is nothing to count', async () => {
  const report = await openReport({
    'GET results/t1': () => [200, { ...RESULT, status: 'Invited', startedAt: null, endsAt: null, timeUsed: null, score: 0 }],
    'GET results/t1/review': () => [200, NO_REVIEW],
  });
  expect(within(report).getByText(/There are no answers\./)).toBeDefined();
  expect(within(report).queryByRole('region', { name: 'Answers' })).toBeNull();
});

test('nothing can be printed before the code is there', async () => {
  let isDown = true;
  fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET results/t1': () => [200, RESULT],
    'GET results/t1/review': () => [200, REVIEW],
    'GET assessments/a1/results': () => [200, RANKING],
    'GET results/submissions/s1': () => (isDown ? [500, {}] : [200, CODE]),
  });
  const print = vi.fn();
  vi.stubGlobal('print', print);
  openPage('/assessments/a1/results/t1/report');
  const again = await screen.findByRole('button', { name: /try again/i });
  expect(screen.queryByRole('button', { name: 'Print or save as PDF' })).toBeNull();
  isDown = false;
  await userEvent.click(again);
  await userEvent.click(await screen.findByRole('button', { name: 'Print or save as PDF' }));
  await waitFor(() => expect(print).toHaveBeenCalledOnce());
  vi.unstubAllGlobals();
});

test('paper is light, and the screen is as before afterwards', () => {
  const theme = () => document.documentElement.dataset['theme'];
  printInLight();
  for (const before of ['dark', 'light'] as const) {
    applyTheme(before);
    window.dispatchEvent(new Event('beforeprint'));
    expect(theme()).toBe('light');
    window.dispatchEvent(new Event('afterprint'));
    expect(theme()).toBe(before);
  }
});
