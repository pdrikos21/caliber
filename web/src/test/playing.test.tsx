/** What a recruiter sees of a recording: the events, and the writing played back. */
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { EditorView } from 'codemirror';
import { expect, test } from 'vitest';

import type { Assessment, AttemptResult, RecordedEvents, RecordedWriting } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';
import { NO_REVIEW } from './samples';

const PASTED = 'print(sum(numbers))';
const RESULT: AttemptResult = {
  candidateName: 'Nikos',
  candidateEmail: 'nikos@example.com',
  assessmentTitle: 'Junior backend developer',
  status: 'Finished',
  score: 0,
  totalPoints: 25,
  isFinal: true,
  deletesAt: null,
  startedAt: '2027-01-01T10:00:00Z',
  endsAt: '2027-01-01T10:10:30Z',
  timeUsed: 18,
  knowsOfEvents: true,
  knowsOfWriting: true,
  skills: [],
  questions: [
    {
      id: 'q1',
      position: 1,
      title: 'Sum and average',
      kind: 'Stdio',
      points: 20,
      score: 0,
      isChoiceRight: null,
      chosenOption: null,
      leftOutTests: 0,
      skills: [],
      submissions: [],
    },
    {
      id: 'q2',
      position: 2,
      title: 'The power cut',
      kind: 'MultipleChoice',
      points: 5,
      score: 0,
      isChoiceRight: null,
      chosenOption: null,
      leftOutTests: 0,
      skills: [],
      submissions: [],
    },
  ],
};
const EVENTS: RecordedEvents = {
  state: 'Available',
  away: [{ from: 62_000, to: 92_000 }],
  pastes: [{ at: 95_000, questionId: 'q1', length: PASTED.length, lines: 1, isOwn: false }],
};
const WRITING: RecordedWriting = {
  state: 'Available',
  pieces: [
    {
      languageKey: 'python',
      language: 'Python',
      at: 60_000,
      text: '',
      edits: [
        { at: 60_100, from: 0, removed: 0, text: '# sum\n', paste: null },
        { at: 95_000, from: 6, removed: 0, text: PASTED, paste: 'Elsewhere' },
        { at: 95_400, from: 0, removed: 6, text: '', paste: null },
      ],
      isBroken: false,
    },
  ],
};

function open(result: Partial<AttemptResult> = {}, more: Answers = {}) {
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf('Recruiter'),
    'GET languages': () => [200, []],
    'GET assessments/a1': () => [200, { questions: [] as Assessment['questions'] }],
    'GET results/t1': () => [200, { ...RESULT, ...result }],
    'GET results/t1/events': () => [200, EVENTS],
    'GET results/t1/review': () => [200, NO_REVIEW],
    'GET results/t1/questions/q1/writing': () => [200, WRITING],
    ...more,
  });
  openPage('/assessments/a1/results/t1');
  return received;
}
/** The text in the player and its marked part. The code lives in a shadow root. */
async function shown() {
  const root = await waitFor(() => [...document.querySelectorAll('li div')].find((element) => element.shadowRoot)!.shadowRoot!);
  const view = EditorView.findFromDOM(root.querySelector<HTMLElement>('.cm-editor')!)!;
  return { text: view.state.doc.toString(), marked: root.querySelector('.cm-elsewhere')?.textContent ?? null };
}

test('the events are listed with their time and their question', async () => {
  open();
  const section = await screen.findByRole('region', { name: 'While the candidate worked' });
  const rows = await within(section).findAllByRole('listitem');
  expect(rows.map(({ textContent }) => textContent).filter((text) => /\d:\d/.test(text))).toEqual([
    '1:02Away for 30 s',
    '1:35Pasted 19 characters in 1 line, copied elsewhere, question 1',
  ]);
  expect(section.textContent).toContain('It is a hint and no proof');
  expect(screen.getByText(/used 18% of the time\./)).toBeDefined();
});

test('the writing is loaded with a click, and moves with the slider and from paste to paste', async () => {
  const received = open();
  const row = await screen.findByRole('button', { name: 'How it was written' });
  expect(received.some(({ request }) => request.endsWith('/writing'))).toBe(false);
  await userEvent.click(row);
  expect(await screen.findByText(/Python, from 1:00 to 1:35 of the attempt\. 1 paste from elsewhere\./)).toBeDefined();
  expect(await shown()).toEqual({ text: '', marked: null });
  // The slider reaches both ends exactly.
  expect(screen.getByRole<HTMLInputElement>('slider').step).toBe('any');

  const slider = screen.getByRole<HTMLInputElement>('slider', { name: 'Moment of the attempt' });
  fireEvent.change(slider, { target: { value: '61000' } });
  expect(slider.getAttribute('aria-valuetext')).toBe('1:01');
  expect(await shown()).toEqual({ text: '# sum\n', marked: null });

  const next = screen.getByRole<HTMLButtonElement>('button', { name: 'Go to the next paste' });
  await userEvent.click(next);
  expect(await shown()).toEqual({ text: `# sum\n${PASTED}`, marked: PASTED });
  expect(next.disabled).toBe(true);
});

test('a click plays it, over a long pause and up to the end', async () => {
  open();
  await userEvent.click(await screen.findByRole('button', { name: 'How it was written' }));
  const speed = await screen.findByLabelText('Speed');
  // Slow enough that even a busy computer finds the button before the end.
  await userEvent.selectOptions(speed, '1x');
  await userEvent.click(screen.getByRole('button', { name: 'Play' }));
  expect(screen.getByRole('button', { name: 'Pause' })).toBeDefined();
  await userEvent.selectOptions(speed, '16x');
  // Half a minute away is no reason to wait: the pause is shortened.
  const again = await screen.findByRole('button', { name: 'Play again' });
  expect(await shown()).toEqual({ text: PASTED, marked: PASTED });
  await userEvent.selectOptions(speed, '1x');
  await userEvent.click(again);
  await userEvent.click(screen.getByRole('button', { name: 'Pause' }));
  expect((await shown()).text).not.toBe(PASTED);
});

test('nothing is shown or asked for that was not announced', async () => {
  const received = open({ knowsOfEvents: false, knowsOfWriting: false });
  await screen.findByText('Nothing submitted.');
  expect(screen.queryByText('While the candidate worked')).toBeNull();
  expect(screen.queryByText('How it was written')).toBeNull();
  expect(received.some(({ request }) => request.includes('/events'))).toBe(false);
});

test('a store that is away and a recording with gaps are said in words', async () => {
  let isAway = true;
  const broken = { ...WRITING.pieces[0]!, isBroken: true };
  open({}, {
    'GET results/t1/events': () => [200, isAway ? { state: 'Unavailable', away: [], pastes: [] } : { ...EVENTS, state: 'Cut' }],
    'GET results/t1/questions/q1/writing': () => [200, { state: 'Available', pieces: [broken] }],
  });
  const section = within(await screen.findByRole('region', { name: 'While the candidate worked' }));
  expect((await section.findByRole('alert')).textContent).toContain('The recording cannot be read right now.');
  isAway = false;
  await userEvent.click(section.getByRole('button', { name: 'Try again' }));
  expect(await section.findByText(/so the end is missing/)).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'How it was written' }));
  expect(await screen.findByText(/so some of the writing is missing/)).toBeDefined();
});
