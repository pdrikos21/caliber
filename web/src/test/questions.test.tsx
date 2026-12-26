/** Writing questions, as a recruiter does it. */
import { fireEvent, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';

import type { AuthoredQuestion, CatalogueLanguage, Role } from '../api/types';
import { fakeApi, sessionOf, type Answers } from './fakeApi';
import { openPage } from './openPage';

const LANGUAGES: CatalogueLanguage[] = [
  { id: 'l1', displayName: 'C++', version: 'C++20, GCC 14', kind: 'Stdio', isEnabled: true },
  { id: 'l2', displayName: 'Python', version: '3.14', kind: 'Stdio', isEnabled: true },
  { id: 'l3', displayName: 'Python', version: '3.9', kind: 'Stdio', isEnabled: false },
  { id: 'l7', displayName: 'SQL', version: 'SQLite 3.46', kind: 'Sql', isEnabled: true },
];

const PROGRAM: AuthoredQuestion = {
  id: 'p1',
  title: 'Sum and average',
  kind: 'Stdio',
  difficulty: 'Easy',
  isPublic: false,
  version: 2,
  isFrozen: true,
  stamp: 'stamp-1',
  statement: 'Print **their sum**.',
  limits: { wallTimeMs: 1500, memoryMb: 128, maxOutputBytes: 65_536, totalTimeMs: 60_000 },
  orderMatters: false,
  languageIds: ['l2', 'l3'],
  tests: [
    { input: '1 2\n', expected: '3\n', isHidden: false, weight: 1 },
    { input: '5 5\n', expected: '10\n', isHidden: true, weight: 4 },
  ],
  options: [],
  explanation: null,
};
/** What the form sends for it. The disabled language cannot be chosen again. */
const CONTENT = {
  statement: PROGRAM.statement,
  languageIds: ['l2'],
  limits: PROGRAM.limits,
  tests: PROGRAM.tests,
};
const CHOICE: AuthoredQuestion = {
  ...PROGRAM,
  id: 'p2',
  title: 'The power cut',
  kind: 'MultipleChoice',
  isPublic: true,
  isFrozen: false,
  limits: null,
  languageIds: [],
  tests: [],
  options: ['Atomicity', 'Consistency', 'Isolation', 'Durability'].map((text) => ({ text, isCorrect: text === 'Atomicity' })),
  explanation: 'All or nothing.',
};

/** An api with two questions, one own and one of the library. */
function authorApi(more: Answers = {}, role: Role = 'Recruiter') {
  const received = fakeApi({
    'POST auth/refresh': () => sessionOf(role),
    'GET languages': () => [200, LANGUAGES],
    'GET problems/p1': () => [200, PROGRAM],
    'GET problems/p2': () => [200, CHOICE],
    ...more,
  });
  return (method: string) => received.filter(({ request }) => request.startsWith(method) && !request.includes('auth/'));
}

const heading = (name: string) => screen.findByRole('heading', { level: 1, name });
const field = (name: string) => screen.getByLabelText<HTMLInputElement>(name);
const write = (name: string, value: string) => fireEvent.change(field(name), { target: { value } });
const save = () => userEvent.click(screen.getByRole('button', { name: 'Save question' }));

test('the list searches and turns pages through the address', async () => {
  const rows = (title: string, total: number) => () => [200, { items: [{ ...PROGRAM, title }], total }] as [number, object];
  authorApi({
    'GET problems?size=20&page=1': rows('Sum and average', 21),
    'GET problems?size=20&page=2': rows('Two date formats', 21),
    'GET problems?size=20&page=1&search=power': rows('The power cut', 1),
    'GET problems?size=20&page=1&search=power&kind=MultipleChoice': () => [200, { items: [], total: 0 }],
  });
  openPage('/questions');
  expect(await screen.findByRole('link', { name: 'Sum and average' })).toBeDefined();
  expect(screen.getByText('Your company')).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Previous page' })).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Next page' }));
  expect(await screen.findByRole('link', { name: 'Two date formats' })).toBeDefined();

  // A search starts at the first page again.
  await userEvent.type(field('Title'), 'power{Enter}');
  expect(await screen.findByRole('link', { name: 'The power cut' })).toBeDefined();
  expect(screen.queryByRole('button', { name: 'Next page' })).toBeNull();
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Kind' }), 'Multiple choice');
  expect(await screen.findByText(/No question matches/)).toBeDefined();
});

test('a program question is written from an empty form', async () => {
  const sent = authorApi({ 'POST problems/code': () => [201, { ...PROGRAM, version: 1, isFrozen: false }] });
  openPage('/questions/new/code');
  await heading('New program question');
  write('Title', 'Sum and average');
  write('Question', 'Print **their sum**.');
  expect(screen.getByText('their sum').tagName).toBe('STRONG');
  // Every enabled language is offered at the start.
  await userEvent.click(field('C++ C++20, GCC 14'));
  write('Time in milliseconds', '1500');
  write('Input 1', '1 2\n');
  write('Expected output 1', '3\n');

  // The second test goes, and with it the only hidden one.
  await userEvent.click(screen.getByRole('button', { name: 'Remove test 2' }));
  expect(screen.getByText(/cannot be published/)).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'Add a test' }));
  expect(screen.queryByText(/cannot be published/)).toBeNull();
  write('Input 2', '5 5\n');
  write('Expected output 2', '10\n');
  fireEvent.change(screen.getAllByLabelText('Weight')[1]!, { target: { value: '4' } });

  await save();
  expect(await screen.findByText('Saved.')).toBeDefined();
  expect(sent('POST').map(({ body }) => body)).toEqual([{ title: 'Sum and average', difficulty: 'Easy', content: CONTENT }]);
});

test('a question about SQL shows its rows as a table while they are written', async () => {
  const saved: AuthoredQuestion = {
    ...PROGRAM,
    title: 'Customers',
    kind: 'Sql',
    isFrozen: false,
    orderMatters: true,
    languageIds: ['l7'],
    tests: [{ input: 'CREATE TABLE a (b);', expected: '[["Ada", null]]', isHidden: false, weight: 1 }],
  };
  const sent = authorApi({ 'POST problems/sql': () => [201, saved], 'GET problems/p1': () => [200, saved] });
  openPage('/questions/new/sql');
  await heading('New SQL question');
  // Languages for programs cannot answer it.
  expect(screen.queryByLabelText('C++ C++20, GCC 14')).toBeNull();
  expect(field('SQL SQLite 3.46').checked).toBe(true);
  write('Title', 'Customers');
  write('Question', 'Who?');
  await userEvent.click(field('The order of the rows counts'));
  await userEvent.click(screen.getByRole('button', { name: 'Remove test 2' }));
  write('Script for the tables 1', 'CREATE TABLE a (b);');

  write('Expected rows 1', '[["Ada", null]');
  expect(screen.getByText(/not an array of rows yet/)).toBeDefined();
  write('Expected rows 1', '[["Ada", null]]');
  expect(screen.getByRole('cell', { name: 'NULL' })).toBeDefined();

  // The next test starts with the same tables.
  await userEvent.click(screen.getByRole('button', { name: 'Add a test' }));
  expect(field('Script for the tables 2').value).toBe('CREATE TABLE a (b);');
  write('Expected rows 2', '[]');
  await save();
  await screen.findByText('Saved.');
  expect(sent('POST')[0]!.body).toMatchObject({
    content: {
      languageIds: ['l7'],
      orderMatters: true,
      tests: [
        { input: 'CREATE TABLE a (b);', expected: '[["Ada", null]]', isHidden: false },
        { input: 'CREATE TABLE a (b);', expected: '[]', isHidden: true },
      ],
    },
  });
  expect(screen.getByText('SQLite 3.46')).toBeDefined();
  expect(screen.getByText('Counts')).toBeDefined();
  expect(screen.getByRole('cell', { name: 'Ada' })).toBeDefined();
});

test('a multiple choice question has one right option', async () => {
  const sent = authorApi({ 'POST problems/choice': () => [201, { ...CHOICE, isPublic: false }] });
  openPage('/questions/new/choice');
  await heading('New multiple choice question');
  write('Title', 'The power cut');
  write('Question', 'Which one?');
  ['A', 'B', 'C', 'D'].forEach((text, index) => write(`Option ${index + 1}`, text));
  await userEvent.click(screen.getByRole('radio', { name: 'Option 3 is right' }));
  await save();
  await heading('The power cut');
  expect(sent('POST')[0]!.body).toEqual({
    title: 'The power cut',
    difficulty: 'Easy',
    content: {
      statement: 'Which one?',
      options: ['A', 'B', 'C', 'D'].map((text) => ({ text, isCorrect: text === 'C' })),
      explanation: null,
    },
  });
});

test('a new title alone creates no new version', async () => {
  const sent = authorApi({ 'PUT problems/p1': () => [200, PROGRAM] });
  openPage('/questions/p1/edit');
  await heading('Change "Sum and average"');
  expect(screen.getByText(/your change becomes version 3/)).toBeDefined();
  write('Title', 'Sum');
  await save();
  await screen.findByText('Saved.');
  expect(sent('PUT').map(({ request, body }) => [request, body])).toEqual([
    ['PUT problems/p1', { title: 'Sum', difficulty: 'Easy' }],
  ]);
});

test('after half a success, another try sends only what is missing', async () => {
  let isAway = true;
  const sent = authorApi({
    'PUT problems/p1/code': () => [200, { ...PROGRAM, version: 3, stamp: 'stamp-2' }],
    'PUT problems/p1': () => (isAway ? [502] : [200, PROGRAM]),
  });
  openPage('/questions/p1/edit');
  await heading('Change "Sum and average"');
  write('Title', 'Sum');
  write('Question', 'Print the sum.');
  await save();
  expect((await screen.findByRole('alert')).textContent).toContain('The question is not saved.');

  isAway = false;
  await save();
  await screen.findByText('Saved.');
  expect(sent('PUT').map(({ request }) => request)).toEqual(['PUT problems/p1/code', 'PUT problems/p1', 'PUT problems/p1']);
  expect(sent('PUT')[0]!.body).toEqual({ stamp: 'stamp-1', content: { ...CONTENT, statement: 'Print the sum.' } });
});

test('a change of a colleague is not overwritten, and the own text stays', async () => {
  authorApi({ 'PUT problems/p1/code': () => [409, { code: 'conflict', detail: 'Somebody else was faster.' }] });
  openPage('/questions/p1/edit');
  await heading('Change "Sum and average"');
  write('Question', 'My text.');
  await save();
  expect((await screen.findByRole('alert')).textContent).toContain('Somebody else was faster.');
  expect(field('Question').value).toBe('My text.');
});

test('a question of the library can be copied but not changed', async () => {
  const sent = authorApi({ 'POST problems/choice': () => [201, { ...CHOICE, id: 'p1' }] });
  openPage('/questions/p2');
  await heading('The power cut');
  const right = screen.getByText('Right answer').closest('li')!;
  expect(within(right).getByText(/Atomicity/)).toBeDefined();
  expect(screen.queryByRole('link', { name: 'Change' })).toBeNull();
  await userEvent.click(screen.getByRole('link', { name: 'Make a copy' }));
  await heading('New multiple choice question');
  expect(field('Title').value).toBe('The power cut (copy)');
  expect(field('Option 1 is right').checked).toBe(true);
  await save();
  await screen.findByText('Saved.');
  expect(sent('POST')).toHaveLength(1);
});

test('for an Admin, the library is the own work', async () => {
  authorApi({}, 'Admin');
  openPage('/questions/p2');
  await heading('The power cut');
  expect(screen.getByRole('link', { name: 'Change' })).toBeDefined();
  expect(screen.getByRole('link', { name: 'Public library' })).toBeDefined();
});

test('a candidate never reaches the questions', async () => {
  const sent = authorApi({ 'GET attempts': () => [200, []] }, 'Candidate');
  openPage('/questions/p1');
  await heading('My assessments');
  expect(sent('GET').map(({ request }) => request)).toEqual(['GET attempts']);
});
