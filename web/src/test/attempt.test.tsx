/** Taking an assessment, as a candidate does it. */
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, test, vi } from 'vitest';

import type { Attempt } from '../api/types';
import { MINUTE_MS, formatTimeLeft, timeLeft, withClock } from '../domain/time';
import { attemptApi } from './attemptApi';
import { openPage } from './openPage';
import { ATTEMPT, CHOICE, PROGRAM, SUMMARY, oneByOne, running } from './samples';

afterEach(() => vi.useRealTimers());

const PUT_CHOICE = 'PUT attempts/a1/choices/q2';
const heading = (name: string) => screen.findByRole('heading', { level: 1, name });
const option = (name: string) => screen.findByRole<HTMLInputElement>('radio', { name });

test('the clock starts with a click, and the first question opens', async () => {
  const api = attemptApi(ATTEMPT, { 'POST attempts/a1/start': () => [200, running(90)] });
  openPage('/attempts/a1');
  await heading('Junior backend developer');
  expect(api.bodies('GET attempts/a1/questions')).toHaveLength(0);

  await userEvent.click(await screen.findByRole('button', { name: 'Start my 90 minutes' }));
  await heading('Sum and average');
  expect(screen.getByRole('timer').textContent).toMatch(/^1:(30:00|29:5\d)$/);
  // Going from question to question never loads them again.
  await userEvent.click(screen.getByRole('link', { name: 'Next question' }));
  await heading('The power cut');
  expect(api.bodies('GET attempts/a1/questions')).toHaveLength(1);
});

test('a program question shows its text, the visible tests and the limits per language', async () => {
  attemptApi(running(60));
  openPage('/attempts/a1/questions/1');
  await heading('Sum and average');
  expect(screen.getByText('their sum').tagName).toBe('STRONG');
  // HTML from an author stays text.
  expect(document.querySelector('article script')).toBeNull();
  expect(screen.getByText('3 more tests are hidden. They count as well.')).toBeDefined();
  expect(within(screen.getByRole('row', { name: /Python/ })).getByText('3 s')).toBeDefined();
});

test('a choice is saved at once and is still there on the way back', async () => {
  const api = attemptApi(running(60), { [PUT_CHOICE]: () => [200, {}] });
  openPage('/attempts/a1/questions/2');
  await userEvent.click(await option('Isolation'));
  expect(await screen.findByText(/^Saved/)).toBeDefined();
  expect(api.bodies(PUT_CHOICE)).toEqual([{ optionId: 'isolation' }]);

  const questions = screen.getByRole('navigation', { name: 'Questions' });
  expect(within(questions).getByRole('link', { name: /The power cut/ }).textContent).toContain('5 points, answered');
  await userEvent.click(within(questions).getByRole('link', { name: /Sum and average/ }));
  await heading('Sum and average');
  await userEvent.click(within(questions).getByRole('link', { name: /The power cut/ }));
  expect((await option('Isolation')).checked).toBe(true);
});

test('of several quick clicks, the last one arrives last', async () => {
  const api = attemptApi(running(60), { [PUT_CHOICE]: () => [200, {}] });
  openPage('/attempts/a1/questions/2');
  await option('Atomicity');
  act(() => {
    for (const name of ['Atomicity', 'Consistency', 'Durability']) {
      screen.getByRole('radio', { name }).click();
    }
  });
  await screen.findByText(/^Saved/);
  // The first one was on its way already. The second one was never needed.
  expect(api.bodies(PUT_CHOICE)).toEqual([{ optionId: 'atomicity' }, { optionId: 'durability' }]);
  expect((await option('Durability')).checked).toBe(true);
});

test('a choice that could not be saved can be sent again', async () => {
  let isAway = true;
  const api = attemptApi(running(60), { [PUT_CHOICE]: () => (isAway ? [502] : [200, {}]) });
  openPage('/attempts/a1/questions/2');
  await userEvent.click(await option('Atomicity'));
  expect((await screen.findByRole('alert')).textContent).toContain('Your answer is not saved.');
  expect(screen.getByRole('link', { name: /The power cut/ }).textContent).toContain('not answered');

  isAway = false;
  await userEvent.click(screen.getByRole('button', { name: 'Save again' }));
  await screen.findByText(/^Saved/);
  expect(api.bodies(PUT_CHOICE)).toHaveLength(2);
});

test('an earlier answer is shown after a reload', async () => {
  attemptApi(running(60), {
    'GET attempts/a1/answers': () => [
      200,
      { submissions: [SUMMARY], choices: [{ questionId: 'q2', optionId: 'consistency' }], questionIds: ['q1', 'q2'] },
    ],
  });
  openPage('/attempts/a1/questions/2');
  expect((await option('Consistency')).checked).toBe(true);
  expect(screen.queryByText(/not answered/)).toBeNull();
});

test('when the time is over, the page says so by itself', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true });
  const api = attemptApi(running(1));
  openPage('/attempts/a1/questions/2');
  await option('Atomicity');
  expect(screen.getByText('Less than 1 minute left.')).toBeDefined();

  const last = running(0, Date.now() + MINUTE_MS);
  api.change({ ...last, status: 'Finished' });
  // First the clock reaches 0:00, then the page asks the server.
  await act(() => vi.advanceTimersByTimeAsync(MINUTE_MS));
  await act(() => vi.advanceTimersByTimeAsync(2000));
  await waitFor(() => expect(screen.getByText(/Your time was over on/)).toBeDefined());
  expect(screen.queryByRole('timer')).toBeNull();
});

test.each<[Attempt, RegExp]>([
  [{ ...ATTEMPT, canStart: false }, /closed this assessment/],
  [{ ...ATTEMPT, canStart: false, status: 'Missed' }, /had to start before/],
  [{ ...running(30), status: 'Finished', finishedAt: '2027-01-01T11:00:00Z' }, /You handed in on 1 January 2027/],
])('an attempt that cannot go on explains why (%#)', async (attempt, text) => {
  attemptApi(attempt);
  openPage('/attempts/a1');
  expect(await screen.findByText(text)).toBeDefined();
  expect(screen.queryByRole('button', { name: /Start/ })).toBeNull();
});

test('questions with an own time come one after the other, and there is no way back', async () => {
  let open = PROGRAM;
  const api = attemptApi(
    { ...ATTEMPT, isTimedPerQuestion: true },
    {
      'POST attempts/a1/start': () => [200, oneByOne(1, 10)],
      'GET attempts/a1/questions': () => [200, [open]],
      'POST attempts/a1/questions/q1/close': () => {
        open = CHOICE;
        return [200, oneByOne(2, 10)];
      },
      'POST attempts/a1/questions/q2/close': () => [
        200,
        { ...oneByOne(2, 0), status: 'Finished', openQuestion: null, finishedAt: '2027-01-01T11:00:00Z' },
      ],
    },
  );
  openPage('/attempts/a1');
  expect(await screen.findByText(/You see the next one only when it opens/)).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'Start with question 1' }));
  await heading('Sum and average');
  expect(screen.getByText('Question 1 of 2, 20 points')).toBeDefined();
  expect(screen.getByText('Time left for this question')).toBeDefined();
  expect(screen.getByRole('timer').textContent).toMatch(/^(10:00|9:5\d)$/);
  expect(screen.queryByRole('navigation', { name: 'Questions' })).toBeNull();

  await userEvent.click(screen.getByRole('button', { name: 'Go to the next question' }));
  await heading('The power cut');
  expect(screen.getByText('Question 2 of 2, 5 points')).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'Hand in' }));
  expect(await screen.findByText(/You handed in on 1 January 2027/)).toBeDefined();
  expect(api.bodies('GET attempts/a1/questions')).toHaveLength(2);
});

test('when the time of a question is over, the next one opens by itself', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true });
  let open = PROGRAM;
  const api = attemptApi(oneByOne(1, 1), { 'GET attempts/a1/questions': () => [200, [open]] });
  // An address of a question that is not open leads to the one that is.
  openPage('/attempts/a1/questions/2');
  await heading('Sum and average');

  open = CHOICE;
  api.change(oneByOne(2, 10, Date.now() + MINUTE_MS));
  await act(() => vi.advanceTimersByTimeAsync(MINUTE_MS));
  await act(() => vi.advanceTimersByTimeAsync(2000));
  await heading('The power cut');
  expect(screen.getByRole('timer').textContent).toMatch(/^(10:00|9:5\d)$/);
});

test('a wrong clock on this computer changes nothing', () => {
  const now = 1_000_000_000_000;
  // This computer is ten minutes ahead of the server, and the answer took two seconds.
  const attempt = withClock(running(30, now), now + 10 * MINUTE_MS - 1000, now + 10 * MINUTE_MS + 1000);
  expect(timeLeft(attempt, now + 10 * MINUTE_MS)).toBe(30 * MINUTE_MS);
  expect(timeLeft(attempt, now + 100 * MINUTE_MS)).toBe(0);
});

test('the time that is left is easy to read', () => {
  expect([5_400_000, 3_849_000, 249_000, 1, 0].map(formatTimeLeft)).toEqual(['1:30:00', '1:04:09', '4:09', '0:01', '0:00']);
});
