/** What a visitor sees and does, tested through the page and not through component internals. */
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { expect, test } from 'vitest';

import { App } from '../App';
import { TRIAL } from '../data/trial';
import { VERDICTS, VERDICT_ORDER } from '../domain/verdicts';

/** Renders the whole application at one address. */
const openPage = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );

test('the trial lists every program with its measurements in words', () => {
  openPage('/');
  expect(within(screen.getByRole('main')).getAllByRole('listitem')).toHaveLength(TRIAL.programs.length);
  // The ruler is a drawing, so it must also say what it shows.
  expect(screen.getByRole('img', { name: /3138 milliseconds, limit 3000/ })).toBeDefined();
  expect(screen.getByRole('img', { name: 'No test ran.' })).toBeDefined();
});

test('opening a program closes the previous one', async () => {
  openPage('/');
  const loop = screen.getByRole('button', { name: /Infinite loop Python/ });
  const crash = screen.getByRole('button', { name: /Crash/ });
  expect(loop.getAttribute('aria-expanded')).toBe('true');

  await userEvent.click(crash);
  expect(crash.getAttribute('aria-expanded')).toBe('true');
  expect(loop.getAttribute('aria-expanded')).toBe('false');
});

test('every verdict has its own code and an explanation', () => {
  openPage('/verdicts');
  for (const verdict of VERDICT_ORDER) {
    expect(screen.getByText(VERDICTS[verdict].meaning)).toBeDefined();
  }
  expect(new Set(VERDICT_ORDER.map((verdict) => VERDICTS[verdict].code)).size).toBe(VERDICT_ORDER.length);
});

test('the theme changes and is remembered', async () => {
  openPage('/');
  await userEvent.click(screen.getByRole('button', { name: 'Use light theme' }));
  expect(document.documentElement.dataset['theme']).toBe('light');
  expect(localStorage.getItem('caliber.theme')).toBe('light');
  expect(screen.getByRole('button', { name: 'Use dark theme' })).toBeDefined();
});

test('an unknown address offers a way back', () => {
  openPage('/nowhere');
  expect(screen.getByRole('link', { name: 'Open the runner trial' }).getAttribute('href')).toBe('/');
});
