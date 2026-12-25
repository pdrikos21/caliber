/** Signing in, registering and following the links of invitations, as a person does it. */
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { Attempt } from '../api/types';
import { fakeApi, sessionOf } from './fakeApi';
import { openPage } from './openPage';

const ATTEMPT: Attempt = {
  id: 'a1',
  title: 'Junior backend developer',
  organizationName: 'Example Software',
  status: 'Waiting',
  canStart: true,
  durationMinutes: 90,
  questionCount: 1,
  totalPoints: 100,
  startBefore: '2027-01-08T16:00:00Z',
  deadline: null,
};

const PASSWORD = 'a long sentence here';

const heading = (name: string) => screen.findByRole('heading', { level: 1, name });
const click = async (role: 'button' | 'link', name: string) => userEvent.click(await screen.findByRole(role, { name }));
const fill = async (label: string, text: string) => userEvent.type(await screen.findByLabelText(label), text);

test('signing in leads back to the page that was asked for', async () => {
  const received = fakeApi({
    'POST auth/login': () => sessionOf('Recruiter'),
    'GET assessments?size=100': () => [200, { items: [], total: 0 }],
  });
  openPage('/assessments');
  await heading('Sign in');
  await fill('Email', 'recruiter@example.com');
  await fill('Password', PASSWORD);
  await click('button', 'Sign in');

  await heading('Assessments');
  expect(await screen.findByText('Your company has no assessments yet.')).toBeDefined();
  expect(received.at(-1)?.authorization).toBe('Bearer token-1');
  expect(document.title).toBe('Assessments | Caliber');
});

test('a wrong password shows the message of the api', async () => {
  fakeApi({ 'POST auth/login': () => [401, { detail: 'The email or the password is wrong.', code: 'auth.failed' }] });
  openPage('/login');
  await fill('Email', 'recruiter@example.com');
  await fill('Password', 'wrong');
  await click('button', 'Sign in');
  expect((await screen.findByRole('alert')).textContent).toBe('The email or the password is wrong.');
  // The person corrects one field and does not start again.
  expect(screen.getByLabelText<HTMLInputElement>('Email').value).toBe('recruiter@example.com');
});

test('an invitation survives the registration and is accepted with a click', async () => {
  const received = fakeApi({
    'POST auth/register': () => sessionOf('Candidate'),
    'POST invitations/accept': () => [200, ATTEMPT],
    'GET attempts': () => [200, [ATTEMPT]],
  });
  openPage('/invitation#secret');
  await heading('You are invited to an assessment');
  await click('link', 'Create an account');
  await fill('Full name', 'Maria Candidate');
  await fill('Email', 'candidate@example.com');
  await fill('Password', PASSWORD);
  await click('button', 'Create account');
  await click('button', 'Accept invitation');

  await heading('My assessments');
  expect((await screen.findByRole('status')).textContent).toContain('Junior backend developer');
  expect(await screen.findByText('90 minutes, 1 question, 100 points')).toBeDefined();
  expect(received.find(({ request }) => request === 'POST invitations/accept')?.body).toEqual({ token: 'secret' });
});

test('an invitation for another address offers another account', async () => {
  let isSignedIn = true;
  fakeApi({
    'POST auth/refresh': () => (isSignedIn ? sessionOf('Candidate') : [401]),
    'POST invitations/accept': () => [422, { detail: 'It was sent to another address.', code: 'invitation.other_email' }],
    'POST auth/logout': () => {
      isSignedIn = false;
      return [204];
    },
  });
  openPage('/invitation#secret');
  await click('button', 'Accept invitation');
  expect((await screen.findByRole('alert')).textContent).toBe('It was sent to another address.');
  await click('button', 'Use another account');
  // The invitation is still here, now for somebody who is signed out.
  expect(await screen.findByRole('link', { name: 'Create an account' })).toBeDefined();
});

test('a recruiter joins with the link of a colleague', async () => {
  const received = fakeApi({
    'POST recruiter-invitations/accept': () => sessionOf('Recruiter'),
    'GET assessments?size=100': () => [200, { items: [], total: 0 }],
  });
  openPage('/join#secret');
  await fill('Full name', 'Maria Recruiter');
  await fill('Password', PASSWORD);
  await click('button', 'Create account');
  await heading('Assessments');
  expect(received.find(({ request }) => request.endsWith('/accept'))?.body).toEqual({
    fullName: 'Maria Recruiter',
    password: PASSWORD,
    token: 'secret',
  });
});

test.each(['/invitation', '/join'])('%s without its secret explains what is missing', async (path) => {
  openPage(path);
  await heading('This link is incomplete');
});

test('the message about a field stands at the field', async () => {
  fakeApi({ 'POST auth/register': () => [400, { errors: { Email: ['This address is not valid.'] } }] });
  openPage('/register');
  await fill('Full name', 'Maria');
  await fill('Email', 'maria@example');
  await fill('Password', PASSWORD);
  await click('button', 'Create account');
  await waitFor(() => expect(screen.getByLabelText('Email').getAttribute('aria-invalid')).toBe('true'));
  const hint = document.getElementById(screen.getByLabelText('Email').getAttribute('aria-describedby')!);
  expect(hint?.textContent).toBe('This address is not valid.');
});

test('the pages of another role lead to the own start page', async () => {
  fakeApi({
    'POST auth/refresh': () => sessionOf('Candidate'),
    'GET attempts': () => [200, []],
  });
  openPage('/assessments');
  await heading('My assessments');
  expect(await screen.findByText(/There is nothing here yet/)).toBeDefined();
});

test('signing out leads to the sign-in page', async () => {
  fakeApi({
    'POST auth/refresh': () => sessionOf('Candidate'),
    'GET attempts': () => [200, []],
    'POST auth/logout': () => [204],
  });
  openPage('/');
  await click('button', 'Sign out');
  await heading('Sign in');
  expect(screen.queryByText('Maria Candidate')).toBeNull();
});

test('a server that is away offers another try', async () => {
  let isAway = true;
  fakeApi({ 'POST auth/refresh': () => [isAway ? 502 : 401] });
  openPage('/');
  await heading('Caliber cannot be reached');
  isAway = false;
  await click('button', 'Try again');
  await heading('Sign in');
});
