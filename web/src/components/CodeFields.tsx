import type { CatalogueLanguage } from '../api/types';
import { expectedRows } from '../domain/rows';
import { newTest, type LimitsDraft, type QuestionDraft, type TestDraft } from '../domain/questions';
import { AuthorCode } from './AuthorCode';
import { Button } from './Button';
import { Field } from './Field';
import { CheckField, TextAreaField } from './FormFields';
import { LanguageChoice } from './LanguageChoice';
import { RowTable } from './RowTable';

/** What the form says, for programs and for queries. */
const WORDS = {
  Stdio: {
    languages: 'Languages',
    languagesHint: 'Candidates choose one of them. An assessment can allow fewer.',
    limitsHint: 'Per test, for C and C++. Slower languages automatically get more time.',
    testsHint:
      'A program reads the input and has to print the expected output. Candidates see the tests that are not hidden as examples.',
    input: 'Input',
    expected: 'Expected output',
  },
  Sql: {
    languages: 'Database',
    languagesHint: 'Say in the question which one it is, because every database has functions of its own.',
    limitsHint: 'Per test. Queries automatically get more time, because the database has to start first.',
    testsHint:
      'Every test starts with an empty database. The script creates its tables and fills them, then the query of the candidate runs. Candidates see the tests that are not hidden as examples.',
    input: 'Script for the tables',
    expected: 'Expected rows',
  },
};

interface Props {
  kind: keyof typeof WORDS;
  draft: QuestionDraft;
  /** Languages that can answer this kind of question right now. */
  languages: CatalogueLanguage[];
  onChange: (changes: Partial<QuestionDraft>) => void;
}

/** What only a question for a program or a query has: languages, limits, tests and code of the author. */
export function CodeFields({ kind, draft, languages, onChange }: Props) {
  const { languageIds, limits, orderMatters, tests } = draft;
  const words = WORDS[kind];
  const isSql = kind === 'Sql';

  const changeTest = (key: number, changes: Partial<TestDraft>) =>
    onChange({ tests: tests.map((test) => (test.key === key ? { ...test, ...changes } : test)) });
  const addTest = () => {
    const test = newTest(Math.max(0, ...tests.map(({ key }) => key)) + 1, true);
    // The next test of a query nearly always has the same tables with other rows.
    onChange({ tests: [...tests, isSql ? { ...test, input: tests.at(-1)?.input ?? '' } : test] });
  };

  /** One limit. The numbers are those of the api, which checks them again. */
  const limitField = (name: keyof LimitsDraft, label: string, min: number, max: number) => (
    <Field
      name={name}
      label={label}
      type="number"
      min={min}
      max={max}
      required
      hint={`From ${min} to ${max}.`}
      value={limits[name]}
      onChange={(event) => onChange({ limits: { ...limits, [name]: event.target.value } })}
    />
  );

  return (
    <>
      <div className="mt-10">
        <LanguageChoice
          legend={words.languages}
          hint={words.languagesHint}
          languages={languages}
          chosen={languageIds}
          onChange={(chosen) => onChange({ languageIds: chosen })}
        />
      </div>

      <h2 className="mt-10 text-lg font-semibold">Limits</h2>
      <p className="mt-1 max-w-[70ch] text-sm text-muted">
        {words.limitsHint}
      </p>
      <div className="mt-4 grid max-w-3xl gap-6 sm:grid-cols-2">
        {limitField('wallTimeMs', 'Time in milliseconds', 100, 20_000)}
        {limitField('memoryMb', 'Memory in MB', 16, 1024)}
        {limitField('maxOutputBytes', 'Output in bytes', 1024, 4_194_304)}
        {limitField('totalTimeMs', 'All tests together, in milliseconds', 1000, 300_000)}
      </div>

      <h2 className="mt-10 text-lg font-semibold">Tests</h2>
      <p className="mt-1 max-w-[70ch] text-sm text-muted">
        {words.testsHint}
      </p>
      {isSql && (
        <>
          <p className="mt-4 max-w-[70ch] text-sm text-muted">
            Write the expected rows as a JSON array, for example <code>[["Ada", 3.5], ["Bob", null]]</code>. The names of
            the columns do not count, and fractions may differ by a millionth.
          </p>
          <div className="mt-4">
            <CheckField
              label="The order of the rows counts"
              checked={orderMatters}
              onChange={(event) => onChange({ orderMatters: event.target.checked })}
            />
          </div>
        </>
      )}
      {!tests.some(({ isHidden }) => isHidden) && (
        <p className="mt-4 max-w-[70ch] text-limit">
          Without a hidden test, an assessment with this question cannot be published. A candidate could simply print the
          answers of the visible ones.
        </p>
      )}
      <ol>
        {tests.map((test, index) => (
          <li key={test.key} className="border-b border-line py-6">
            <fieldset>
              <legend className="sr-only">Test {index + 1}</legend>
              <div className="grid gap-4 md:grid-cols-2">
                <TextAreaField
                  label={`${words.input} ${index + 1}`}
                  isMono
                  rows={isSql ? 8 : 4}
                  value={test.input}
                  onChange={(event) => changeTest(test.key, { input: event.target.value })}
                />
                <div className="grid min-w-0 content-start gap-4">
                  <TextAreaField
                    label={`${words.expected} ${index + 1}`}
                    isMono
                    rows={4}
                    value={test.expected}
                    onChange={(event) => changeTest(test.key, { expected: event.target.value })}
                  />
                  {isSql && test.expected.trim() && <RowPreview text={test.expected} />}
                </div>
              </div>
              <div className="mt-4 flex flex-wrap items-center gap-x-8 gap-y-3">
                <CheckField
                  label="Hidden from candidates"
                  checked={test.isHidden}
                  onChange={(event) => changeTest(test.key, { isHidden: event.target.checked })}
                />
                <label className="flex items-center gap-2">
                  Weight
                  <input
                    type="number"
                    min={1}
                    max={100}
                    required
                    value={test.weight}
                    onChange={(event) => changeTest(test.key, { weight: event.target.value })}
                    className="w-20 rounded-panel border border-muted bg-surface px-3 py-1 text-right font-mono"
                  />
                </label>
                <button
                  type="button"
                  onClick={() => onChange({ tests: tests.filter(({ key }) => key !== test.key) })}
                  className="ml-auto text-action underline underline-offset-4"
                >
                  Remove test {index + 1}
                </button>
              </div>
            </fieldset>
          </li>
        ))}
      </ol>
      <div className="mt-6 flex flex-wrap items-center gap-4">
        <Button look="quiet" disabled={tests.length >= 100} onClick={addTest}>
          Add a test
        </Button>
        <p className="text-sm text-muted">A test with weight 2 brings twice the points of one with weight 1.</p>
      </div>
      <AuthorCode draft={draft} languages={languages} noun={isSql ? 'query' : 'program'} onChange={onChange} />
    </>
  );
}

/** Shows at once whether the text is what the author means. */
function RowPreview({ text }: { text: string }) {
  const rows = expectedRows(text);
  return rows ? (
    <RowTable label="As a table" result={rows} />
  ) : (
    <p className="text-sm text-limit">
      This is not an array of rows yet. Every row is an array of texts, numbers and null.
    </p>
  );
}
