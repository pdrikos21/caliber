/** Practising before the clock starts, and the switch of the company for it. */
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { EditorView } from 'codemirror';
import { expect, test } from 'vitest';

import type { Assessment, PracticeRoom } from '../api/types';
import { attemptApi } from './attemptApi';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, JUDGED, NO_CRITERIA, PROGRAM, QUERY, QUEUED, running } from './samples';

const WAITING = { ...ATTEMPT, offersPractice: true };
const PROGRAM_TASK = {
  ...PROGRAM,
  id: 'p1',
  points: 0,
  title: 'Add two numbers',
  languages: PROGRAM.languages.map((language) => ({ ...language, starterCode: `// ${language.key}` })),
};
const QUERY_TASK = { ...QUERY, id: 'p2', points: 0, title: 'The long books' };
const ROOM: PracticeRoom = { questions: [PROGRAM_TASK, QUERY_TASK], submissions: [] };
const TRY = 'POST attempts/a1/practice';

/** The text of the only editor. It lives in a shadow root, where the usual queries do not look. */
async function editor(): Promise<EditorView> {
  const root = await waitFor(() => [...document.querySelectorAll('article div')].find((element) => element.shadowRoot)!.shadowRoot!);
  return EditorView.findFromDOM(root.querySelector<HTMLElement>('.cm-editor')!)!;
}

const practiceApi = (more: Answers = {}) => attemptApi(WAITING, { 'GET attempts/a1/practice': () => [200, ROOM], ...more });

test('a candidate practises, reads the result and goes back to the start', async () => {
  const api = practiceApi({
    [TRY]: () => [201, { ...QUEUED, questionId: 'p1' }],
    'GET practice/s1': () => [200, { ...JUDGED, questionId: 'p1' }],
    'GET practice/s1/report': () => [200, { isAvailable: false, compilerOutput: null, tests: [] }],
  });
  openPage('/attempts/a1');
  await userEvent.click(await screen.findByRole('link', { name: 'Practise before you start' }));
  expect(await screen.findByText(/Nothing on this page counts, and Example Software sees nothing of it/)).toBeDefined();
  expect((await editor()).state.doc.toString()).toBe('// cpp');

  // The program that everybody finds there can be submitted as it is, because it has a mistake to look at.
  await userEvent.click(screen.getByRole('button', { name: 'Submit program' }));
  expect(api.bodies(TRY)).toEqual([{ questionId: 'p1', languageId: 'l1', source: '// cpp' }]);
  expect(await screen.findByText('This is practice, so nothing counts.')).toBeDefined();
  expect(await screen.findByText('1 of 4 tests passed', {}, { timeout: 3000 })).toBeDefined();
  // The result comes from the address for practice, and never from the one for answers.
  await waitFor(() => expect(api.bodies('GET practice/s1/report')).toHaveLength(1));
  expect(api.bodies('GET submissions/s1')).toHaveLength(0);

  await userEvent.click(screen.getByRole('link', { name: 'Back to the start page' }));
  expect(await screen.findByRole('button', { name: 'Start my 90 minutes' })).toBeDefined();
  expect(api.bodies('POST attempts/a1/start')).toHaveLength(0);
});

test('a program and a query are practised one after the other, and nothing gets lost', async () => {
  practiceApi();
  openPage('/attempts/a1/practice');
  const view = await editor();
  act(() => view.dispatch({ changes: { from: 0, to: view.state.doc.length, insert: 'mine' } }));
  await userEvent.click(screen.getByRole('button', { name: 'A query' }));
  expect(screen.getByRole('heading', { name: 'The long books' })).toBeDefined();
  expect(screen.getByRole('button', { name: 'Submit query' })).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'A program' }));
  expect((await editor()).state.doc.toString()).toBe('mine');
});

test('without an offer or after the start, the address leads to the attempt itself', async () => {
  attemptApi(ATTEMPT);
  const page = openPage('/attempts/a1/practice');
  expect(await screen.findByRole('button', { name: 'Start my 90 minutes' })).toBeDefined();
  expect(screen.queryByRole('region', { name: 'Practice' })).toBeNull();
  page.unmount();

  attemptApi(running(60));
  openPage('/attempts/a1/practice');
  expect(await screen.findByRole('heading', { level: 1, name: PROGRAM.title })).toBeDefined();
});

test('a company switches the practice off with one click', async () => {
  const assessment: Assessment = {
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
    hasPractice: true,
    hiddenFeedback: 'OnlyTheNumber',
    hintsAfterJudging: true,
    deletesAfterDays: null,
    deletesFrom: null,
    ...NO_CRITERIA,
    questions: [],
  };
  let isDown = true;
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, assessment],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'PUT assessments/a1/practice': () => (isDown ? [500] : [200, { ...assessment, hasPractice: false }]),
  });
  openPage('/assessments/a1');
  const setting = within(await screen.findByRole('region', { name: 'Practice' }));
  const box = setting.getByRole<HTMLInputElement>('checkbox');
  expect(box.checked).toBe(true);

  // The box shows what is stored, and not what somebody wished.
  await userEvent.click(box);
  expect(await setting.findByRole('alert')).toBeDefined();
  expect(box.checked).toBe(true);
  isDown = false;
  await userEvent.click(box);
  await waitFor(() => expect(box.checked).toBe(false));
  expect(setting.queryByRole('alert')).toBeNull();
  expect(received.findLast(({ request }) => request.startsWith('PUT'))?.body).toEqual({ isOffered: false });
});
