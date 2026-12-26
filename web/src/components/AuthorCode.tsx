import { useState } from 'react';

import type { CatalogueLanguage } from '../api/types';
import { solutionLanguageOf, type QuestionDraft } from '../domain/questions';
import { Button } from './Button';
import { CodeEditor } from './CodeEditor';
import { SelectField } from './FormFields';

interface Props {
  draft: QuestionDraft;
  /** Languages that can answer this kind of question right now. */
  languages: CatalogueLanguage[];
  /** "program" or "query". */
  noun: string;
  onChange: (changes: Partial<QuestionDraft>) => void;
}

/** The code that an author can add to a question: what candidates start with, and a solution. */
export function AuthorCode({ draft, languages, noun, onChange }: Props) {
  const { languageIds, starterCode, solution } = draft;
  const offered = languages.filter(({ id }) => languageIds.includes(id));
  const [chosenId, setChosenId] = useState('');
  // At first the language that has code already. The chosen one can also lose its tick above.
  const starter =
    offered.find(({ id }) => id === chosenId) ?? offered.find(({ id }) => starterCode[id]?.trim()) ?? offered[0];
  const solved = offered.find(({ id }) => id === solutionLanguageOf(draft));

  return (
    <>
      <Part
        title="Starter code"
        hint={`What candidates find in the editor, for example a ${noun} with a mistake to correct. Without it, the editor is empty.`}
        action="Write starter code"
        wasWritten={Object.values(starterCode).some((source) => source.trim())}
        languages={offered}
        language={starter}
        source={starter ? (starterCode[starter.id] ?? '') : ''}
        // A language without a mark starts empty, which is easy to forget.
        nameOf={({ id, displayName }) => (starterCode[id]?.trim() ? `${displayName}, written` : displayName)}
        onLanguage={setChosenId}
        onSource={(source) => starter && onChange({ starterCode: { ...starterCode, [starter.id]: source } })}
      />
      <Part
        title="Reference solution"
        hint="Caliber runs it against all tests whenever you save. An assessment can only be published after it has passed. Candidates never see it."
        action="Write a solution"
        wasWritten={solution.source.trim() !== ''}
        languages={offered}
        language={solved}
        source={solution.source}
        nameOf={({ displayName }) => displayName}
        onLanguage={(languageId) => onChange({ solution: { ...solution, languageId } })}
        onSource={(source) => solved && onChange({ solution: { languageId: solved.id, source } })}
      />
    </>
  );
}

interface PartProps {
  title: string;
  hint: string;
  /** What the button says that opens the editor. */
  action: string;
  wasWritten: boolean;
  languages: CatalogueLanguage[];
  language: CatalogueLanguage | undefined;
  source: string;
  nameOf: (language: CatalogueLanguage) => string;
  onLanguage: (id: string) => void;
  onSource: (source: string) => void;
}

/** Most questions need no code of the author, so the editor opens only when somebody wants it. */
function Part({
  title,
  hint,
  action,
  wasWritten,
  languages,
  language,
  source,
  nameOf,
  onLanguage,
  onSource,
}: PartProps) {
  const [isOpen, setOpen] = useState(wasWritten);
  return (
    <section aria-label={title} className="mt-10">
      <h2 className="text-lg font-semibold">{title}</h2>
      <p className="mt-1 max-w-[70ch] text-sm text-muted">{hint}</p>
      {!language ? (
        <p className="mt-4 text-sm text-muted">Choose a language first.</p>
      ) : !isOpen ? (
        <div className="mt-4">
          <Button look="quiet" onClick={() => setOpen(true)}>
            {action}
          </Button>
        </div>
      ) : (
        <>
          {languages.length > 1 && (
            <div className="mt-4 max-w-60">
              <SelectField
                label={`${title} in`}
                value={language.id}
                onChange={(event) => onLanguage(event.target.value)}
              >
                {languages.map((entry) => (
                  <option key={entry.id} value={entry.id}>
                    {nameOf(entry)}
                  </option>
                ))}
              </SelectField>
            </div>
          )}
          <div className="mt-4">
            <CodeEditor
              // Another language gets an editor of its own, so undo never brings back foreign code.
              key={language.id}
              label={`${title} in ${language.displayName}`}
              languageKey={language.key}
              value={source}
              onChange={onSource}
            />
          </div>
          <p className="mt-2 text-sm text-muted">
            Press Escape and then Tab to leave the editor with the keyboard. An empty editor means none.
          </p>
        </>
      )}
    </section>
  );
}
