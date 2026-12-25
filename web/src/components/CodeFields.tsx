import type { CatalogueLanguage } from '../api/types';
import { newTest, type LimitsDraft, type QuestionDraft, type TestDraft } from '../domain/questions';
import { Button } from './Button';
import { Field } from './Field';
import { CheckField, TextAreaField } from './FormFields';

interface Props {
  draft: QuestionDraft;
  /** Languages for programs that can be chosen right now. */
  languages: CatalogueLanguage[];
  onChange: (changes: Partial<QuestionDraft>) => void;
}

/** What only a program question has: languages, limits and tests. */
export function CodeFields({ draft, languages, onChange }: Props) {
  const { languageIds, limits, tests } = draft;

  const toggleLanguage = (id: string, isChosen: boolean) =>
    // In the order of the catalogue, so ticking a box twice leaves everything as it was.
    onChange({
      languageIds: languages
        .map((language) => language.id)
        .filter((known) => (known === id ? isChosen : languageIds.includes(known))),
    });
  const changeTest = (key: number, changes: Partial<TestDraft>) =>
    onChange({ tests: tests.map((test) => (test.key === key ? { ...test, ...changes } : test)) });
  const addTest = () => onChange({ tests: [...tests, newTest(Math.max(0, ...tests.map(({ key }) => key)) + 1, true)] });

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
      <fieldset className="mt-10">
        <legend className="text-lg font-semibold">Languages</legend>
        <p className="mt-1 text-sm text-muted">Candidates choose one of them. An assessment can allow fewer.</p>
        <div className="mt-4 flex flex-wrap gap-x-8 gap-y-3">
          {languages.map(({ id, displayName, version }) => (
            <CheckField
              key={id}
              label={
                <>
                  {displayName} <span className="text-sm text-muted">{version}</span>
                </>
              }
              checked={languageIds.includes(id)}
              onChange={(event) => toggleLanguage(id, event.target.checked)}
            />
          ))}
        </div>
      </fieldset>

      <h2 className="mt-10 text-lg font-semibold">Limits</h2>
      <p className="mt-1 max-w-[70ch] text-sm text-muted">
        Per test, for C and C++. Slower languages automatically get more time.
      </p>
      <div className="mt-4 grid max-w-3xl gap-6 sm:grid-cols-2">
        {limitField('wallTimeMs', 'Time in milliseconds', 100, 20_000)}
        {limitField('memoryMb', 'Memory in MB', 16, 1024)}
        {limitField('maxOutputBytes', 'Output in bytes', 1024, 4_194_304)}
        {limitField('totalTimeMs', 'All tests together, in milliseconds', 1000, 300_000)}
      </div>

      <h2 className="mt-10 text-lg font-semibold">Tests</h2>
      <p className="mt-1 max-w-[70ch] text-sm text-muted">
        A program reads the input and has to print the expected output. Candidates see the tests that are not hidden as
        examples.
      </p>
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
                  label={`Input ${index + 1}`}
                  isMono
                  rows={4}
                  value={test.input}
                  onChange={(event) => changeTest(test.key, { input: event.target.value })}
                />
                <TextAreaField
                  label={`Expected output ${index + 1}`}
                  isMono
                  rows={4}
                  value={test.expected}
                  onChange={(event) => changeTest(test.key, { expected: event.target.value })}
                />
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
    </>
  );
}
