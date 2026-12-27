/** What is recorded: the two switches, what candidates read, and what the page sends while they work. */
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { EditorView } from 'codemirror';
import { expect, test } from 'vitest';

import type { Chunk } from '../activity/chunk';
import type { Assessment, Attempt } from '../api/types';
import { attemptApi } from './attemptApi';
import { fakeApi, sessionOf } from './fakeApi';
import { openPage } from './openPage';
import { ATTEMPT, NO_CRITERIA, running } from './samples';

const ACTIVITY = 'POST attempts/a1/activity';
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

test('a company decides about both switches on their own', async () => {
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, ASSESSMENT],
    'GET assessments/a1/invitations?size=20&page=1': () => [200, { items: [], total: 0 }],
    'PUT assessments/a1/recording': () => [200, { ...ASSESSMENT, recordsEvents: true }],
  });
  openPage('/assessments/a1');
  const setting = within(await screen.findByRole('region', { name: 'What is recorded' }));
  const boxes = setting.getAllByRole<HTMLInputElement>('checkbox');
  expect(boxes.map(({ checked }) => checked)).toEqual([false, false]);
  expect(setting.queryByRole('button')).toBeNull();

  await userEvent.click(setting.getByLabelText('Leaving the page and pasting'));
  expect(setting.getByText(/Candidates read about it before they start/)).toBeDefined();
  await userEvent.click(setting.getByRole('button', { name: 'Save this setting' }));
  await waitFor(() => expect(setting.queryByRole('button')).toBeNull());
  expect(received.find(({ request }) => request.startsWith('PUT'))?.body).toEqual({ events: true, writing: false });
});

test.each<[string, Partial<Attempt>, includes: string[], excludes: string[]]>([
  ['events', { recordsEvents: true }, ['for how long', 'but not the text'], ['play back', 'compared']],
  ['writing', { recordsWriting: true }, ['play back', 'paste nothing private'], ['for how long', 'compared']],
  ['both', { recordsEvents: true, recordsWriting: true }, ['for how long', 'play back'], ['but not the text']],
  ['a comparison only', { comparesSolutions: true }, ['compared'], ['Nothing outside this page']],
])('the notice says what is recorded: %s', async (_, told, includes, excludes) => {
  const api = attemptApi({ ...ATTEMPT, ...told }, { 'POST attempts/a1/start': () => [422, { code: 'attempt.notice_changed' }] });
  openPage('/attempts/a1');
  const notice = await screen.findByRole('region', { name: 'What the company looks at' });
  includes.forEach((text) => expect(notice.textContent).toContain(text));
  excludes.forEach((text) => expect(notice.textContent).not.toContain(text));

  // The page confirms exactly what it has shown.
  await userEvent.click(screen.getByRole('button', { name: /^Start my/ }));
  await waitFor(() =>
    expect(api.bodies('POST attempts/a1/start')).toEqual([
      {
        knowsOfSimilarity: told.comparesSolutions ?? false,
        knowsOfEvents: told.recordsEvents ?? false,
        knowsOfWriting: told.recordsWriting ?? false,
        deletesAfterDays: null,
      },
    ]),
  );
});

/** The editor lives in a shadow root, where the usual queries do not look. */
async function editor(): Promise<EditorView> {
  const root = await waitFor(() => {
    const host = [...document.querySelectorAll('article div')].find((element) => element.shadowRoot);
    return host!.shadowRoot!;
  });
  return EditorView.findFromDOM(root.querySelector<HTMLElement>('.cm-editor')!)!;
}

test('the page sends how a program is written, also when it closes', async () => {
  const api = attemptApi({ ...running(60), recordsEvents: true, recordsWriting: true }, { [ACTIVITY]: () => [204] });
  openPage('/attempts/a1/questions/1');
  expect(await screen.findByText('Recorded: leaving the page and pasting, and every change in the editor.')).toBeDefined();
  const view = await editor();
  act(() => {
    view.dispatch({ changes: { from: 0, insert: 'typed' }, userEvent: 'input.type' });
    view.dispatch({ changes: { from: 5, insert: ' and pasted' }, userEvent: 'input.paste' });
    // Without a person, as when an old submission comes back into the editor.
    view.dispatch({ changes: { from: 0, to: 16, insert: 'by the page' } });
  });
  window.dispatchEvent(new Event('pagehide'));

  await waitFor(() => expect(api.bodies(ACTIVITY).length).toBeGreaterThan(0));
  const chunks = api.bodies(ACTIVITY) as Chunk[];
  const pieces = chunks.flatMap((chunk) => chunk.pieces);
  expect(pieces[0]).toMatchObject({ questionId: 'q1', languageId: 'l1', start: { text: '' } });
  expect(pieces.flatMap(({ edits }) => edits).map(({ text, paste }) => [text, paste])).toEqual([
    ['typed', undefined],
    [' and pasted', 'Elsewhere'],
    ['by the page', 'Own'],
  ]);
  expect(chunks.flatMap(({ moments }) => moments).filter(({ kind }) => kind === 'Pasted')).toHaveLength(1);
});

test('without an announcement the page sends nothing', async () => {
  const api = attemptApi(running(60), { [ACTIVITY]: () => [204] });
  openPage('/attempts/a1/questions/1');
  const view = await editor();
  act(() => view.dispatch({ changes: { from: 0, insert: 'typed' }, userEvent: 'input.type' }));
  window.dispatchEvent(new Event('pagehide'));
  window.dispatchEvent(new Event('blur'));
  expect(screen.queryByText(/^Recorded/)).toBeNull();
  await act(() => new Promise((resolve) => setTimeout(resolve, 100)));
  expect(api.bodies(ACTIVITY)).toEqual([]);
});
