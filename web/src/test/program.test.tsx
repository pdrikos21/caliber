/** Writing a program, submitting it and handing in, as a candidate does it. */
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { EditorView } from 'codemirror';
import { expect, test } from 'vitest';

import type { Report } from '../api/types';
import { attemptApi } from './attemptApi';
import type { Answers } from './fakeApi';
import { openPage } from './openPage';
import { JUDGED, PROGRAM, QUERY, QUEUED, SUMMARY, oneByOne, running } from './samples';

const SUBMIT = 'POST attempts/a1/submissions';
const REPORT: Report = {
  isAvailable: true,
  compilerOutput: null,
  tests: [
    {
      position: 1,
      exitCode: 0,
      stdout: { text: '4\n', isCut: false },
      stderr: { text: 'debug: n = 2', isCut: true },
    },
  ],
};
const WITH_SUBMISSION: Answers = {
  'GET attempts/a1/answers': () => [200, { submissions: [SUMMARY], choices: [], questionIds: ['q1', 'q2'] }],
  'GET submissions/s1': () => [200, JUDGED],
  'GET submissions/s1/report': () => [200, REPORT],
};

/** The editor lives in a shadow root, where the usual queries do not look. */
async function editor(): Promise<EditorView> {
  const root = await waitFor(() => {
    const host = [...document.querySelectorAll('article div')].find((element) => element.shadowRoot);
    return host!.shadowRoot!;
  });
  return EditorView.findFromDOM(root.querySelector<HTMLElement>('.cm-editor')!)!;
}
const textOf = async () => (await editor()).state.doc.toString();
async function write(text: string) {
  const view = await editor();
  act(() => view.dispatch({ changes: { from: 0, to: view.state.doc.length, insert: text } }));
}
const submitButton = () => screen.getByRole<HTMLButtonElement>('button', { name: 'Submit program' });

test('a program is submitted, and the page waits for its verdict', async () => {
  let isJudged = false;
  const api = attemptApi(running(60), {
    [SUBMIT]: () => [201, QUEUED],
    'GET submissions/s1': () => [200, isJudged ? JUDGED : QUEUED],
    'GET submissions/s1/report': () => [200, REPORT],
  });
  openPage('/attempts/a1/questions/1');
  await editor();
  // An empty program would only cost one of the submissions per minute.
  expect(submitButton().disabled).toBe(true);

  await write('int main() {}');
  await userEvent.click(submitButton());
  expect(await screen.findByText('Waiting for the verdict.')).toBeDefined();
  expect(api.bodies(SUBMIT)).toEqual([{ questionId: 'q1', languageId: 'l1', source: 'int main() {}' }]);
  expect(screen.getByText('The best submission counts.')).toBeDefined();
  await waitFor(() => expect(api.bodies('GET submissions/s1')).toHaveLength(1), { timeout: 3000 });

  isJudged = true;
  expect(await screen.findByText('1 of 4 tests passed', {}, { timeout: 3000 })).toBeDefined();
  expect(await screen.findByText('Test 1, expected output')).toBeDefined();
  const asked = api.bodies('GET submissions/s1').length;
  // After the verdict, the page stops asking every second.
  await act(() => new Promise((resolve) => setTimeout(resolve, 1200)));
  expect(api.bodies('GET submissions/s1')).toHaveLength(asked);
});

test('the result shows every test, and the output of visible ones only', async () => {
  attemptApi(running(60), WITH_SUBMISSION);
  openPage('/attempts/a1/questions/1');
  expect(await screen.findByText('Your output')).toBeDefined();
  // C++ has one second here. Only the visible test has a time, because the others could give a hidden test away.
  expect(screen.getAllByRole('img', { name: /^Test times/ }).map((ruler) => ruler.getAttribute('aria-label'))).toEqual([
    'Test times 120 milliseconds, limit 1000 milliseconds.',
  ]);
  expect(screen.getByText(/Time and memory of hidden tests are not shown/)).toBeDefined();
  expect(screen.getAllByText('hidden')).toHaveLength(3);
  expect(screen.getAllByRole('region')).toHaveLength(1);
  expect(screen.getByText('Error output, exit code 0, only the beginning')).toBeDefined();
});

test('a compile error shows what the compiler said', async () => {
  attemptApi(running(60), {
    ...WITH_SUBMISSION,
    'GET attempts/a1/answers': () => [
      200,
      { submissions: [{ ...SUMMARY, verdict: 'CompileError', passedTests: 0, judgedTests: 0 }], choices: [], questionIds: ['q1', 'q2'] },
    ],
    'GET submissions/s1': () => [200, { ...JUDGED, verdict: 'CompileError', tests: [] }],
    'GET submissions/s1/report': () => [
      200,
      { isAvailable: true, compilerOutput: { text: 'main.cpp:1: error', isCut: false }, tests: [] },
    ],
  });
  openPage('/attempts/a1/questions/1');
  expect(await screen.findByText('main.cpp:1: error')).toBeDefined();
  expect(screen.queryByText(/tests passed/)).toBeNull();
});

test('a draft survives a reload, and every language has its own', async () => {
  attemptApi(running(60));
  const page = openPage('/attempts/a1/questions/1');
  await write('// C++');
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Language' }), 'Python');
  expect(await textOf()).toBe('');
  await write('# Python');
  page.unmount();

  openPage('/attempts/a1/questions/1');
  expect(await textOf()).toBe('# Python');
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Language' }), 'C++');
  expect(await textOf()).toBe('// C++');
});

test('an earlier version goes back into the editor', async () => {
  attemptApi(running(60), WITH_SUBMISSION);
  openPage('/attempts/a1/questions/1');
  await write('something worse');
  await userEvent.click(await screen.findByRole('button', { name: 'Put this version into the editor' }));
  expect(await textOf()).toBe('int main() {}');
  expect(screen.getByText('The best submission counts.')).toBeDefined();
});

test('a refused submission says so and keeps the program', async () => {
  attemptApi(running(60), { [SUBMIT]: () => [429] });
  openPage('/attempts/a1/questions/1');
  await write('int main() {}');
  await userEvent.click(submitButton());
  expect((await screen.findByRole('alert')).textContent).toBe(
    'Your program is not submitted. Too many attempts. Wait a minute, then try again.',
  );
  expect(await textOf()).toBe('int main() {}');
});

test('leaving a question for good says that the latest version gets lost', async () => {
  attemptApi(oneByOne(1, 10), { 'GET attempts/a1/questions': () => [200, [PROGRAM]] });
  // The page for handing in belongs to assessments where all questions are open.
  openPage('/attempts/a1/hand-in');
  await write('almost done');
  expect(
    screen.getByRole('button', { name: 'Go to the next question without submitting my latest version' }),
  ).toBeDefined();
  await write('');
  expect(screen.getByRole('button', { name: 'Go to the next question' })).toBeDefined();
});

test('before handing in, the page shows what is missing', async () => {
  const api = attemptApi(running(60), {
    ...WITH_SUBMISSION,
    'POST attempts/a1/finish': () => [
      200,
      { ...running(60), status: 'Finished', finishedAt: '2027-01-01T11:00:00Z' },
    ],
  });
  openPage('/attempts/a1/questions/1');
  await write('a better idea');
  await userEvent.click(screen.getByRole('link', { name: 'Finish and hand in' }));
  await screen.findByRole('heading', { level: 1, name: 'Hand in' });
  const main = within(screen.getByRole('main'));
  expect(main.getByText('Your latest version is not submitted')).toBeDefined();
  expect(main.getByText('Not answered')).toBeDefined();
  expect(api.bodies('POST attempts/a1/finish')).toHaveLength(0);

  await userEvent.click(main.getByRole('button', { name: 'Hand in now' }));
  expect(await screen.findByText(/You handed in on 1 January 2027/)).toBeDefined();
  // Somebody else may use this computer next.
  await waitFor(() => expect(Object.keys(localStorage).filter((key) => key.includes('draft'))).toEqual([]));
});

test('Java and C# say what they expect of a program', async () => {
  const java = { id: 'l5', key: 'java', displayName: 'Java', version: 'JDK 25', timeMultiplier: 2, starterCode: null };
  const csharp = { id: 'l6', key: 'csharp', displayName: 'C#', version: 'C# 14, .NET 10', timeMultiplier: 2, starterCode: null };
  attemptApi(running(60), {
    'GET attempts/a1/questions': () => [200, [{ ...PROGRAM, languages: [...PROGRAM.languages, java, csharp] }]],
  });
  openPage('/attempts/a1/questions/1');
  await editor();
  expect(screen.queryByText(/called Main/)).toBeNull();
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Language' }), 'Java');
  expect(screen.getByText(/the class with the main method is called Main/)).toBeDefined();
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Language' }), 'C#');
  expect(screen.queryByText(/called Main/)).toBeNull();
  expect(screen.getByText(/namespaces of a new console project are already there/)).toBeDefined();
});

test('the code that belongs to a question is not a work of the candidate', async () => {
  const given = 'print(1)\n';
  const [cpp, python] = PROGRAM.languages;
  attemptApi(running(60), {
    'GET attempts/a1/questions': () => [200, [{ ...PROGRAM, languages: [cpp, { ...python!, starterCode: given }] }]],
  });
  openPage('/attempts/a1/questions/1');
  // Python is not the first language, but the one with the code.
  expect(await textOf()).toBe(given);
  expect(screen.getByText(/The program that you found here belongs to the question\./)).toBeDefined();
  // Nothing would be lost, so nothing warns.
  expect(screen.queryByText(/not submitted yet/)).toBeNull();
  expect(screen.queryByRole('button', { name: 'Go back to the given program' })).toBeNull();

  await write('print(2)\n');
  expect(screen.getByText(/not submitted yet/)).toBeDefined();
  await userEvent.click(screen.getByRole('button', { name: 'Go back to the given program' }));
  expect(await textOf()).toBe(given);

  // The other language has no code of its own.
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Language' }), 'C++');
  expect(await textOf()).toBe('');
});

/** An attempt with one query, judged like this on its visible test. */
function queryApi(exitCode: number, stdout: string, stderr: string) {
  const summary = { ...SUMMARY, languageId: 'l7', verdict: exitCode === 0 ? 'WrongAnswer' : 'RuntimeError' };
  const tests = [{ position: 1, isHidden: false, verdict: summary.verdict, wallTimeMs: 90, cpuTimeMs: 80, peakMemoryKb: 9_216, isLeftOut: false }];
  return attemptApi(running(60), {
    'GET attempts/a1/questions': () => [200, [QUERY]],
    'GET attempts/a1/answers': () => [200, { submissions: [summary], choices: [], questionIds: ['q1', 'q2'] }],
    'GET submissions/s1': () => [200, { ...JUDGED, ...summary, source: 'SELECT 1', tests }],
    'GET submissions/s1/report': () => [
      200,
      {
        ...REPORT,
        tests: [{ position: 1, exitCode, stdout: { text: stdout, isCut: false }, stderr: { text: stderr, isCut: false } }],
      },
    ],
    [SUBMIT]: () => [201, { ...QUEUED, id: 's2', languageId: 'l7' }],
  });
}

test('a query shows tables and not JSON', async () => {
  const api = queryApi(0, '["name", "sum"]\n["Bob", null]\n["", 15.0]\n', '');
  openPage('/attempts/a1/questions/1');
  const expected = await screen.findByRole('table', { name: 'Expected rows 1' });
  expect(within(expected).getAllByRole('cell').map(({ textContent }) => textContent)).toEqual(['Ada', '15', 'Bob', 'NULL']);
  expect(screen.getByText(/The order of the rows counts\./)).toBeDefined();

  expect(await screen.findByText('The query ran, but its rows differ from the expected ones.')).toBeDefined();
  const own = screen.getByRole('table', { name: 'Your rows' });
  expect(within(own).getAllByRole('columnheader').map(({ textContent }) => textContent)).toEqual(['name', 'sum']);
  // An empty text is not the same as NULL, so it does not look the same.
  expect(within(own).getAllByRole('cell').map(({ textContent }) => textContent)).toEqual(['Bob', 'NULL', '(empty text)', '15']);

  // There is only one database, so there is no choice of a language.
  await write('SELECT name FROM customers');
  await userEvent.click(screen.getByRole('button', { name: 'Submit query' }));
  expect(api.bodies(SUBMIT)).toEqual([{ questionId: 'q1', languageId: 'l7', source: 'SELECT name FROM customers' }]);
});

test('a query that is refused shows the message of the database', async () => {
  queryApi(1, '', 'near "FORM": syntax error');
  openPage('/attempts/a1/questions/1');
  expect(await screen.findByText('near "FORM": syntax error')).toBeDefined();
  expect(screen.getByText('Message of the database')).toBeDefined();
  expect(screen.queryByRole('table', { name: 'Your rows' })).toBeNull();
});
