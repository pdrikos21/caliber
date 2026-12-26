/** Bringing recruiters in, and what an Admin does with companies and languages. */
import { fireEvent, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { CatalogueLanguage, ColleagueInvitation, Company, Role } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';

const COMPANY: Company = { id: 'c1', name: 'Initech', isActive: true };
const SUSPENDED: Company = { ...COMPANY, isActive: false };
const INVITED: ColleagueInvitation = { id: 'i1', email: 'nikos@example.com', expiresAt: '2027-01-08T16:00:00Z' };
const JAVA: CatalogueLanguage = { id: 'l1', key: 'java', timeMultiplier: 2, displayName: 'Java', version: 'JDK 25', kind: 'Stdio', isEnabled: true };
const PYTHON: CatalogueLanguage = { ...JAVA, id: 'l2', displayName: 'Python', version: '3.14', isEnabled: false };

const LIST = 'GET organizations?size=20&page=1';
const OF_COMPANY = 'recruiter-invitations?organizationId=c1';

/** An api for one role. Returns everything that changes something. */
function apiFor(role: Role, answers: Answers) {
  const received = fakeApi({ 'POST auth/refresh': () => sessionOf(role), ...answers });
  return () =>
    received
      .filter(({ request }) => !request.startsWith('GET') && !request.includes('auth/'))
      .map(({ request, body }) => (body === undefined ? [request] : [request, body]));
}

const heading = (name: string) => screen.findByRole('heading', { level: 1, name });
const click = async (role: 'button' | 'link', name: string) => userEvent.click(await screen.findByRole(role, { name }));
const write = async (name: string, value: string) =>
  fireEvent.change(await screen.findByLabelText(name), { target: { value } });

test('a recruiter invites a colleague and takes the invitation back', async () => {
  let open: ColleagueInvitation[] = [];
  const sent = apiFor('Recruiter', {
    'GET recruiter-invitations': () => [200, open],
    'POST recruiter-invitations': () => {
      open = [INVITED];
      return [201, { invitation: INVITED, token: 'secret' }];
    },
    'DELETE recruiter-invitations/i1': () => {
      open = [];
      return [204];
    },
    'GET assessments?size=20&page=1': () => [200, { items: [], total: 0 }],
  });
  openPage('/');
  await click('link', 'Colleagues');
  await heading('Colleagues');
  expect(await screen.findByText('Nobody has an open link.')).toBeDefined();

  await write('Email of the recruiter', 'nikos@example.com');
  await click('button', 'Create link');
  const link = await screen.findByLabelText<HTMLInputElement>('Link for nikos@example.com');
  expect(link.value).toBe(`${window.location.origin}/join#secret`);

  await click('button', 'Withdraw the invitation of nikos@example.com');
  expect(await screen.findByText('Nobody has an open link.')).toBeDefined();
  // The link does not work any more, so nobody should copy it.
  expect(screen.queryByLabelText('Link for nikos@example.com')).toBeNull();
  // The company is not in the request. The api takes it from the account.
  expect(sent()).toEqual([
    ['POST recruiter-invitations', { email: 'nikos@example.com' }],
    ['DELETE recruiter-invitations/i1'],
  ]);
});

test('an Admin creates a company and invites its first recruiter', async () => {
  const sent = apiFor('Admin', {
    [LIST]: () => [200, { items: [{ ...SUSPENDED, id: 'c2', name: 'Umbrella' }], total: 1 }],
    'POST organizations': () => [201, COMPANY],
    'GET organizations/c1': () => [200, COMPANY],
    [`GET ${OF_COMPANY}`]: () => [200, []],
    'POST recruiter-invitations': () => [201, { invitation: INVITED, token: 'secret' }],
  });
  openPage('/');
  await heading('Companies');
  expect((await screen.findByRole('link', { name: 'Umbrella' })).closest('li')!.textContent).toContain('Suspended');
  expect(screen.getByText('1 company')).toBeDefined();

  await write('New company', 'Initech');
  await click('button', 'Create company');
  await heading('Initech');
  await write('Email of the recruiter', 'nikos@example.com');
  await click('button', 'Create link');
  expect(await screen.findByLabelText('Link for nikos@example.com')).toBeDefined();
  expect(sent()).toEqual([
    ['POST organizations', { name: 'Initech' }],
    ['POST recruiter-invitations', { email: 'nikos@example.com', organizationId: 'c1' }],
  ]);
});

test('suspending takes two clicks, and lifting it one', async () => {
  const sent = apiFor('Admin', {
    'GET organizations/c1': () => [200, COMPANY],
    [`GET ${OF_COMPANY}`]: () => [200, [INVITED]],
    [`DELETE recruiter-invitations/i1?organizationId=c1`]: () => [422, { code: 'invitation.used', detail: 'It was used.' }],
    'POST organizations/c1/suspend': () => [200, SUSPENDED],
    'POST organizations/c1/activate': () => [200, COMPANY],
  });
  openPage('/companies/c1');
  await click('button', 'Withdraw the invitation of nikos@example.com');
  expect((await screen.findByRole('alert')).textContent).toBe('It was used.');

  await click('button', 'Suspend company');
  expect(screen.getByText(/those who have started can finish/)).toBeDefined();
  await click('button', 'Suspend now');
  expect(await screen.findByText('Suspended')).toBeDefined();
  // A link for a suspended company would lead nowhere.
  expect(screen.queryByLabelText('Email of the recruiter')).toBeNull();

  await click('button', 'Lift the suspension');
  expect(await screen.findByText('Active')).toBeDefined();
  expect(screen.getByLabelText('Email of the recruiter')).toBeDefined();
  expect(sent().slice(1)).toEqual([['POST organizations/c1/suspend'], ['POST organizations/c1/activate']]);
});

test('a company gets another name', async () => {
  const sent = apiFor('Admin', {
    'GET organizations/c1': () => [200, COMPANY],
    [`GET ${OF_COMPANY}`]: () => [200, []],
    'PUT organizations/c1': () => [200, { ...COMPANY, name: 'Initrode' }],
  });
  openPage('/companies/c1');
  await heading('Initech');
  expect(screen.queryByRole('button', { name: 'Save this name' })).toBeNull();
  await write('Name of the company', ' Initrode ');
  await click('button', 'Save this name');
  await heading('Initrode');
  expect(screen.queryByRole('button', { name: 'Save this name' })).toBeNull();
  expect(sent()).toEqual([['PUT organizations/c1', { name: ' Initrode ' }]]);
});

test('an Admin decides which languages are offered', async () => {
  const sent = apiFor('Admin', {
    'GET languages': () => [200, [JAVA, PYTHON]],
    'POST languages/l1/disable': () => [200, { ...JAVA, isEnabled: false }],
    'POST languages/l2/enable': () => [200, { ...PYTHON, isEnabled: true }],
  });
  openPage('/languages');
  await click('button', 'Stop offering: Java JDK 25');
  await click('button', 'Offer again: Python 3.14');
  await screen.findByRole('button', { name: 'Stop offering: Python 3.14' });
  const rows = screen.getAllByRole('row').slice(1);
  expect(rows.map((row) => within(row).getAllByRole('cell')[2]!.textContent)).toEqual(['Not offered', 'Offered']);
  expect(sent()).toEqual([['POST languages/l1/disable'], ['POST languages/l2/enable']]);
});

test('a recruiter never sees the pages of an Admin', async () => {
  apiFor('Recruiter', {});
  openPage('/companies');
  await screen.findByRole('link', { name: 'Colleagues' });
  expect(screen.queryByRole('heading', { name: 'Companies' })).toBeNull();
  expect(screen.queryByRole('link', { name: 'Languages' })).toBeNull();
});
