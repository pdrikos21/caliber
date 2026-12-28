/** Skills: naming them, reading results by them, and two candidates side by side. */
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, AssessmentQuestion, AttemptResult, Ranking, RankingEntry, SubmittedCode } from '../api/types';
import { percentOf, proposalsFor, withSkills } from '../domain/skills';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { NO_CRITERIA, NO_REVIEWS } from './samples';

const QUESTION: AssessmentQuestion = {
  id: 'q1',
  problemId: 'p1',
  position: 1,
  points: 20,
  minutes: null,
  languageIds: [],
  skills: ['SQL'],
  title: 'Sum and average',
  kind: 'Stdio',
  difficulty: 'Easy',
  version: 1,
  newestVersion: 1,
  leftOutTests: 0,
};
const ASSESSMENT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Published',
  isTimedPerQuestion: false,
  durationMinutes: 60,
  totalPoints: 30,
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
  questions: [QUESTION],
};
const ELENI: RankingEntry = {
  attemptId: 't1',
  candidateName: 'Eleni',
  candidateEmail: 'eleni@example.com',
  status: 'Finished',
  startedAt: '2027-01-01T10:00:00Z',
  score: 26.66,
  isFinal: true,
  deletesAt: null,
  betterThan: 100,
  questionScores: [16.66, 10],
  skillScores: [16.66, 26.66],
};
const NIKOS: RankingEntry = {
  ...ELENI,
  attemptId: 't2',
  candidateName: 'Nikos',
  candidateEmail: 'nikos@example.com',
  score: 20,
  betterThan: 50,
  questionScores: [20, 0],
  skillScores: [20, 20],
};
const RANKING: Ranking = {
  assessmentTitle: 'Junior backend developer',
  totalPoints: 30,
  isFinal: true,
  countedCandidates: 0,
  questions: [
    { id: 'q1', position: 1, title: 'Sum and average', points: 20, leftOutTests: 0, answered: 0, solved: 0, seconds: null },
    { id: 'q2', position: 2, title: 'The power cut', points: 10, leftOutTests: 0, answered: 0, solved: 0, seconds: null },
  ],
  skills: [
    { name: 'SQL', points: 20 },
    { name: 'Design', points: 30 },
  ],
  candidates: [
    ELENI,
    NIKOS,
    { ...NIKOS, attemptId: 't3', candidateName: 'Maria', score: 0, betterThan: 0, questionScores: [0, 0], skillScores: [0, 0] },
    { ...NIKOS, attemptId: 't4', candidateName: 'Petros', status: 'Waiting', startedAt: null },
  ],
};
const resultOf = ({ attemptId, candidateName, candidateEmail, score, questionScores }: RankingEntry): AttemptResult => ({
  candidateName,
  candidateEmail,
  assessmentTitle: 'Junior backend developer',
  status: 'Finished',
  score,
  totalPoints: 30,
  isFinal: true,
  deletesAt: null,
  startedAt: '2027-01-01T10:00:00Z',
  endsAt: '2027-01-01T10:22:05Z',
  timeUsed: 37,
  knowsOfEvents: false,
  knowsOfWriting: false,
  skills: [],
  questions: [
    {
      ...{ id: 'q1', position: 1, title: 'Sum and average', kind: 'Stdio', points: 20, isChoiceRight: null, chosenOption: null },
      leftOutTests: 0,
      score: questionScores[0]!,
      skills: ['SQL'],
      // The newest one was worse, so it is not the one that counts.
      submissions: [0, questionScores[0]!].map((points, index) => ({
        id: `${attemptId}-${index}`,
        languageId: 'l2',
        submittedAt: '2027-01-01T10:05:00Z',
        status: 'Completed',
        verdict: points === 20 ? 'Accepted' : 'WrongAnswer',
        score: points,
        failureCode: null,
      })),
    },
    {
      ...{ id: 'q2', position: 2, title: 'The power cut', kind: 'MultipleChoice', points: 10, submissions: [] },
      score: questionScores[1]!,
      skills: ['Design'],
      isChoiceRight: questionScores[1] === 10,
      chosenOption: questionScores[1] === 10 ? 'Atomicity' : 'Isolation',
      leftOutTests: 0,
    },
  ],
});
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

function recruiterApi(more: Answers = {}) {
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET problems/skills': () => [200, ['Clean code', 'SQL', 'Testing']],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'GET assessments/a1/results': () => [200, RANKING],
    'GET assessments/a1/reviews': () => [200, NO_REVIEWS],
    'GET results/t1': () => [200, resultOf(ELENI)],
    'GET results/t2': () => [200, resultOf(NIKOS)],
    'GET results/t3': () => [200, resultOf(RANKING.candidates[2]!)],
    'GET results/submissions/t1-1': () => [200, codeOf('print(1)')],
    'GET results/submissions/t2-1': () => [200, codeOf('print(2)')],
    ...more,
  });
  return (method: string) => received.filter(({ request }) => request.startsWith(method) && !request.includes('auth/'));
}
const click = (role: 'button' | 'link', name: string | RegExp) => screen.findByRole(role, { name }).then((it) => userEvent.click(it));
/** The names in an open field for skills. */
const named = () => screen.queryAllByRole('button', { name: /^Remove / }).map((button) => button.getAttribute('aria-label')!.slice(7));

test('names are tidied, and a percentage never says too much', () => {
  expect(withSkills(['SQL'], ' clean   code ,sql,, Testing')).toEqual(['SQL', 'clean code', 'Testing']);
  expect(withSkills(['1', '2', '3', '4'], '5,6')).toEqual(['1', '2', '3', '4', '5']);
  expect(proposalsFor(['Clean code', 'SQL'], ['sql'])).toEqual(['Clean code']);
  expect([percentOf(16.66, 20), percentOf(0.29, 1), percentOf(19.99, 20), percentOf(20, 20), percentOf(0, 0)]).toEqual([
    83, 29, 99, 100, 0,
  ]);
});

test('skills are typed, proposed and removed, and saved after publishing as well', async () => {
  const sent = recruiterApi({
    'PUT assessments/a1/questions/q1/skills': ({ body }) => [
      200,
      { ...ASSESSMENT, questions: [{ ...QUESTION, skills: (body as { skills: string[] }).skills }] },
    ],
  });
  openPage('/assessments/a1');
  await click('button', 'Skills of question 1');
  const field = screen.getByLabelText<HTMLInputElement>('Skills in this assessment');
  // What is there already is not proposed again.
  await waitFor(() => expect([...field.list!.options].map(({ value }) => value)).toEqual(['Clean code', 'Testing']));
  await userEvent.type(field, 'Testing{Enter}sql{Enter}Design,');
  expect(named()).toEqual(['SQL', 'Testing', 'Design']);
  await userEvent.click(screen.getByRole('button', { name: 'Remove SQL' }));
  // Somebody types a name and clicks on "Save" at once.
  await userEvent.type(field, 'Clean code');
  await click('button', 'Save skills');
  await waitFor(() => expect(screen.queryByRole('form', { name: 'Skills of question 1' })).toBeNull());
  expect(sent('PUT').map(({ body }) => body)).toEqual([{ skills: ['Testing', 'Design', 'Clean code'] }]);
  const tags = within(screen.getByRole('list', { name: 'Skills' })).getAllByRole('listitem');
  expect(tags.map(({ textContent }) => textContent)).toEqual(['Testing', 'Design', 'Clean code']);
});

test('a question gets its skills, and the list is limited to one of them', async () => {
  const saved = { id: 'p1', title: 'Which one?', kind: 'MultipleChoice', difficulty: 'Easy', isPublic: false, version: 1 };
  const details = { skills: ['SQL'], isFrozen: false, stamp: '1', statement: 'x', limits: null, orderMatters: false, languageIds: [], tests: [] };
  const question = { ...saved, ...details, starterCode: [], solution: null, options: [], explanation: null };
  const sent = recruiterApi({
    'POST problems/choice': () => [201, question],
    'GET problems/p1': () => [200, question],
    'GET problems?size=20&page=1': () => [200, { items: [question, { ...question, id: 'p2', title: 'Other' }], total: 2 }],
    'GET problems?size=20&page=1&skill=SQL': () => [200, { items: [question], total: 1 }],
  });
  const page = openPage('/questions/new/choice');
  for (const label of ['Title', 'Question', 'Option 1', 'Option 2', 'Option 3', 'Option 4']) {
    fireEvent.change(await screen.findByLabelText(label), { target: { value: label } });
  }
  await userEvent.type(screen.getByLabelText('Skills'), 'a,b,c,d,e,');
  expect(screen.getByLabelText<HTMLInputElement>('Skills').disabled).toBe(true);
  expect(screen.getByText(/a question cannot have more/)).toBeDefined();
  await click('button', 'Save question');
  await screen.findByText('Saved.');
  expect(sent('POST')[0]!.body).toMatchObject({ skills: ['a', 'b', 'c', 'd', 'e'] });
  page.unmount();

  openPage('/questions');
  await screen.findByRole('link', { name: 'Other' });
  await userEvent.selectOptions(await screen.findByRole('combobox', { name: 'Skill' }), 'SQL');
  await waitFor(() => expect(screen.queryByRole('link', { name: 'Other' })).toBeNull());
  expect(await screen.findByRole('link', { name: 'Which one?' })).toBeDefined();
});

test('the ranking changes from questions to skills', async () => {
  recruiterApi();
  openPage('/assessments/a1/results');
  await userEvent.selectOptions(await screen.findByRole('combobox', { name: 'Points per' }), 'Skill');
  const people = within(screen.getAllByRole('table')[0]!);
  expect(people.getAllByRole('columnheader').slice(4).map(({ textContent }) => textContent)).toEqual(['SQL of 20', 'Design of 30']);
  const rows = people.getAllByRole('row').slice(1);
  expect(rows.map((row) => within(row).getAllByRole('cell').slice(3).map(({ textContent }) => textContent))).toEqual([
    ['83% 16.66', '88% 26.66'],
    ['100% 20', '66% 20'],
    ['0% 0', '0% 0'],
    // Nobody has points before the start.
    ['', ''],
  ]);
  expect(screen.getByText(/do not add up to the total/)).toBeDefined();
});

test('two candidates stand side by side, with the solutions that count', async () => {
  const sent = recruiterApi();
  openPage('/assessments/a1/results');
  await click('link', 'Compare two candidates');
  // The two best ones, until somebody chooses others.
  const rowOf = async (name: string) =>
    within(await screen.findByRole('row', { name: new RegExp(`^${name}`) })).getAllByRole('cell').map(({ textContent }) => textContent);
  expect(await rowOf('All points')).toEqual(['88% 26.66 / 30', '66% 20 / 30']);
  expect(await rowOf('Used')).toEqual(['37% of the time', '37% of the time']);
  expect(await rowOf('SQL')).toEqual(['83% 16.66 / 20', '100% 20 / 20']);
  expect(await rowOf('2. The power cut')).toEqual(['100% 10 / 10', '0% 0 / 10']);

  // No code is loaded before somebody wants to read it, and then the best one of each.
  expect(sent('GET').some(({ request }) => request.includes('submissions'))).toBe(false);
  await click('button', '1. Sum and average');
  const first = await screen.findByRole('region', { name: 'Answer of Eleni' });
  expect(await within(first).findByText('16.66 / 20')).toBeDefined();
  expect(await within(screen.getByRole('region', { name: 'Answer of Nikos' })).findByText('Accepted')).toBeDefined();
  expect(sent('GET').filter(({ request }) => request.includes('submissions'))).toHaveLength(2);
  await click('button', '2. The power cut');
  expect(screen.getByRole('region', { name: 'Answer of Nikos' }).textContent).toBe('NikosIsolation Wrong');

  // Whoever is chosen twice changes places instead. Somebody who has not started is no choice.
  const lists = ['First candidate', 'Second candidate'].map((name) => screen.getByRole<HTMLSelectElement>('combobox', { name }));
  expect([...lists[0]!.options].map(({ value }) => value)).toEqual(['t1', 't2', 't3']);
  await userEvent.selectOptions(lists[0]!, 't2');
  expect(lists.map(({ value }) => value)).toEqual(['t2', 't1']);
  expect(await rowOf('All points')).toEqual(['66% 20 / 30', '88% 26.66 / 30']);
  await userEvent.selectOptions(lists[1]!, 't3');
  expect(await rowOf('All points')).toEqual(['66% 20 / 30', '0% 0 / 30']);
});

test('one candidate alone is compared with nobody', async () => {
  recruiterApi({ 'GET assessments/a1/results': () => [200, { ...RANKING, candidates: [ELENI, RANKING.candidates[3]] }] });
  openPage('/assessments/a1/compare');
  expect(await screen.findByText('This needs two candidates who have started.')).toBeDefined();
});
