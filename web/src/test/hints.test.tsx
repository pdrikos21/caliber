/** Judging first: the switch, and what a page says while hints are held back. */
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Assessment, AttemptResult, RecordedEvents, RecordedWriting, Review, Similarity } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { NO_CRITERIA, NO_REVIEW } from './samples';

const ASSESSMENT: Assessment = {
  id: 'a1',
  title: 'Junior backend developer',
  status: 'Published',
  isTimedPerQuestion: false,
  durationMinutes: 60,
  totalPoints: 10,
  languageIds: [],
  stamp: 'stamp-1',
  comparisonFrom: null,
  similarityFrom: null,
  recordsEvents: true,
  recordsWriting: true,
  hasPractice: false,
  hiddenFeedback: 'OnlyTheNumber',
  hintsAfterJudging: true,
  deletesAfterDays: null,
  deletesFrom: null,
  ...NO_CRITERIA,
  criteria: [{ id: 'c1', name: 'Design', weight: 1, hint: null }],
  questions: [],
};
const RESULT: AttemptResult = {
  candidateName: 'Eleni',
  candidateEmail: 'eleni@example.com',
  assessmentTitle: 'Junior backend developer',
  status: 'Finished',
  score: 0,
  totalPoints: 10,
  isFinal: true,
  deletesAt: null,
  startedAt: '2027-01-01T10:00:00Z',
  endsAt: '2027-01-01T10:10:00Z',
  timeUsed: 17,
  knowsOfEvents: true,
  knowsOfWriting: true,
  skills: [],
  questions: [
    {
      id: 'q1',
      position: 1,
      title: 'Sum',
      kind: 'Stdio',
      points: 10,
      score: 0,
      skills: [],
      submissions: [],
      chosenOption: null,
      leftOutTests: 0,
      isChoiceRight: null,
    },
  ],
};
const WAITING: Review = { ...NO_REVIEW, criteria: ASSESSMENT.criteria };
const JUDGED: Review = {
  ...WAITING,
  showsOthers: true,
  own: {
    recruiterName: 'Rania',
    isAbstention: false,
    handedInAt: '2027-01-02T10:00:00Z',
    changedAt: null,
    average: 4,
    comment: null,
    grades: [4],
  },
  team: { count: 1, average: 4, criteria: [{ count: 1, average: 4, lowest: 4, highest: 4 }] },
};
const READING: Review = { ...JUDGED, own: { ...JUDGED.own!, isAbstention: true, average: null, grades: [null] } };

/** An api that opens its hints with the own scorecard, as the real one does. */
function companyApi(more: Answers = {}, result = RESULT) {
  let isOpen = false;
  const open = (review: Review): [number, Review] => {
    isOpen = true;
    return [200, review];
  };
  return fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'GET results/t1': () => [200, result],
    'GET results/t1/review': () => [200, WAITING],
    'PUT results/t1/review/scorecard': () => open(JUDGED),
    'POST results/t1/review/abstention': () => open(READING),
    'GET results/t1/events': () => {
      const events: RecordedEvents = isOpen
        ? { state: 'Available', away: [{ from: 60_000, to: 90_000 }], pastes: [] }
        : { state: 'HeldBack', away: [], pastes: [] };
      return [200, events];
    },
    'GET results/t1/questions/q1/writing': () => {
      const writing: RecordedWriting = { state: isOpen ? 'Available' : 'HeldBack', pieces: [] };
      return [200, writing];
    },
    ...more,
  });
}
const candidatePage = () => openPage('/assessments/a1/results/t1');
const working = async () => within(await screen.findByRole('region', { name: 'While the candidate worked' }));

test('one click decides whether judging comes first', async () => {
  let isDown = true;
  const received = companyApi({
    'PUT assessments/a1/hints': () => (isDown ? [500] : [200, { ...ASSESSMENT, hintsAfterJudging: false }]),
  });
  openPage('/assessments/a1');
  const setting = within(await screen.findByRole('region', { name: 'Judging first' }));
  const box = setting.getByRole<HTMLInputElement>('checkbox');
  expect(setting.queryByText(/has no criteria yet/)).toBeNull();
  await userEvent.click(box);
  expect(await setting.findByRole('alert')).toBeDefined();
  expect(box.checked).toBe(true);
  isDown = false;
  await userEvent.click(box);
  await waitFor(() => expect(box.checked).toBe(false));
  expect(received.findLast(({ request }) => request.startsWith('PUT'))?.body).toEqual({ afterJudging: false });
});

test('without criteria the setting says that nothing is held back', async () => {
  companyApi({ 'GET assessments/a1': () => [200, { ...ASSESSMENT, criteria: [] }] });
  openPage('/assessments/a1');
  expect(await screen.findByText(/nobody can give grades, and nothing is held back/)).toBeDefined();
});

test('the own scorecard opens the hints without loading the page again', async () => {
  const received = companyApi();
  candidatePage();
  const section = await working();
  expect(await section.findByText(/There is a recording\. It opens after your own scorecard/)).toBeDefined();
  // Nothing that sounds like a finding, not even "nothing was pasted".
  expect(section.queryByText(/pasted|in front/)).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'How it was written' }));
  await waitFor(() => expect(screen.getAllByText(/There is a recording/)).toHaveLength(2));

  await userEvent.click(within(await screen.findByRole('group', { name: 'Design' })).getByRole('radio', { name: '4' }));
  await userEvent.click(screen.getByRole('button', { name: 'Hand in' }));
  expect(await screen.findByText('Your scorecard is handed in. You see the others and all hints now.')).toBeDefined();
  expect(await (await working()).findByText(/Away from the page 1 time/)).toBeDefined();
  expect(screen.queryByText(/There is a recording/)).toBeNull();
  expect(received.filter(({ request }) => request === 'GET results/t1')).toHaveLength(1);
});

test('whoever gives no grades says so and sees the hints, also as the first one', async () => {
  companyApi();
  candidatePage();
  await userEvent.click(await screen.findByRole('button', { name: 'I give no grades' }));
  expect(screen.getByText(/You see all hints at once, but you can never give grades/)).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'Show me the hints' }));
  expect(await (await working()).findByText(/Away from the page 1 time/)).toBeDefined();
});

test('while the candidate works, the page says when the recording opens', async () => {
  companyApi({}, { ...RESULT, status: 'Running' });
  candidatePage();
  expect(await (await working()).findByText(/when the candidate has finished and you have handed in/)).toBeDefined();
});

test('similar solutions say how many candidates wait for a scorecard', async () => {
  const found: Similarity = {
    assessmentTitle: 'Junior backend developer',
    from: 70,
    compared: 1,
    notTold: 0,
    notJudged: 2,
    leftOut: 0,
    tooShort: 0,
    pairCount: 0,
    pairs: [],
  };
  companyApi({ 'GET assessments/a1/similarity': () => [200, found] });
  openPage('/assessments/a1/similar');
  expect(await screen.findByText(/^2 candidates left out, because you have not judged them yet/)).toBeDefined();
  expect(screen.getByText('No two of the compared solutions share 70% or more.')).toBeDefined();
  expect(screen.getByRole('link', { name: 'Candidates to judge' }).getAttribute('href')).toBe('/assessments/a1/results');
});
