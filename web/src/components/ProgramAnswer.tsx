import { useId, useState } from 'react';

import type { Recorder } from '../activity/recorder';
import type { Question, SubmissionSummary } from '../api/types';
import { isUnsubmitted, sourceOf, type Draft } from '../domain/drafts';
import type { Place } from '../hooks/useSubmissions';
import { useSubmit } from '../hooks/useSubmit';
import { Button } from './Button';
import { CodeEditor } from './CodeEditor';
import { Problem } from './Notice';
import { SubmissionRow } from './SubmissionRow';

const READS_AND_PRINTS = 'Read from the standard input and print to the standard output.';

/** What a language asks of a program beyond its own rules. By the key of the catalogue. */
const NOTES: Record<string, string> = {
  java: 'Everything goes into one file, and the class with the main method is called Main.',
  csharp: 'Everything goes into one file. The namespaces of a new console project are already there.',
};

interface Props {
  question: Question;
  draft: Draft;
  /** Notes how the answer is written, or null when nobody announced it. */
  recorder: Recorder | null;
  onDraft: (changes: Partial<Draft>) => void;
  /** The submissions for this question, newest first. */
  submissions: SubmissionSummary[];
  onSubmit: (languageId: string, source: string) => Promise<void>;
  /** A practice looks the same, but nothing of it counts. */
  place?: Place;
}

/** Where a candidate writes a program or a query, submits it, and reads what the tests said. */
export function ProgramAnswer({ question, draft, recorder, onDraft, submissions, onSubmit, place = 'submissions' }: Props) {
  const languageFieldId = useId();
  const [submission, run] = useSubmit();
  // Without a choice of the candidate, the newest submission is the open one.
  const [chosenId, setChosenId] = useState<string | null>(null);
  const openId = chosenId ?? submissions[0]?.id;

  const { languageId, sources } = draft;
  const language = question.languages.find(({ id }) => id === languageId)!;
  const source = sourceOf(draft);
  const given = language.starterCode;
  const isEmpty = source.trim() === '';
  const isSql = question.kind === 'Sql';
  const noun = isSql ? 'query' : 'program';
  const whatCounts = place === 'practice' ? 'This is practice, so nothing counts.' : 'The best submission counts.';
  const note = isSql
    ? `Write one SELECT for ${language.version}. It can read the tables, but not change them.`
    : [NOTES[language.key], READS_AND_PRINTS].filter(Boolean).join(' ');

  const submit = () => {
    if (!isEmpty) {
      void run(async () => {
        await onSubmit(languageId, source);
        setChosenId(null);
      });
    }
  };

  return (
    <>
      <div className="mt-10 mb-3 flex flex-wrap items-end justify-between gap-4">
        <h2 className="text-lg font-semibold">Your {noun}</h2>
        {/* A question about SQL usually has one database, so there is nothing to choose. */}
        <div className={isSql && question.languages.length === 1 ? 'hidden' : 'flex items-center gap-3'}>
          <label htmlFor={languageFieldId} className="text-sm text-muted">
            Language
          </label>
          <select
            id={languageFieldId}
            value={languageId}
            onChange={(event) => onDraft({ languageId: event.target.value })}
            className="rounded-panel border border-muted bg-surface px-3 py-2"
          >
            {question.languages.map(({ id, displayName, version }) => (
              <option key={id} value={id}>
                {isSql ? version : displayName}
              </option>
            ))}
          </select>
        </div>
      </div>
      <CodeEditor
        // Another language gets an editor of its own, so undo never brings back foreign code.
        key={languageId}
        label={`Your ${noun} in ${language.displayName}`}
        languageKey={language.key}
        value={source}
        onChange={(text) => onDraft({ sources: { ...sources, [languageId]: text } })}
        onSubmit={submit}
        onOpen={(text) => recorder?.open(question.id, languageId, text)}
        onSplice={(...change) => recorder?.change(...change)}
      />
      <p className="mt-2 text-sm text-muted">
        {given !== null && `The ${noun} that you found here belongs to the question. `}
        {note} Press Escape and then Tab to leave the editor with the keyboard.
      </p>
      {submission.problem && (
        <div className="mt-4 max-w-[70ch]">
          <Problem>
            Your {noun} is not submitted. {submission.problem}
          </Problem>
        </div>
      )}
      <div className="mt-4 flex flex-wrap items-center gap-4">
        <Button disabled={isEmpty || submission.isPending} onClick={submit}>
          Submit {noun}
        </Button>
        {given !== null && source !== given && (
          <Button look="quiet" onClick={() => onDraft({ sources: { ...sources, [languageId]: given } })}>
            Go back to the given {noun}
          </Button>
        )}
        <p className="text-sm text-muted">
          {isUnsubmitted(draft, question.languages) ? 'This version is not submitted yet. Ctrl+Enter submits it.' : whatCounts}
        </p>
      </div>
      {submissions.length > 0 && (
        <>
          <h2 className="mt-10 text-lg font-semibold">Your submissions</h2>
          <ul className="mt-4 border-t border-line">
            {submissions.map((entry) => (
              <SubmissionRow
                key={entry.id}
                submission={entry}
                place={place}
                question={question}
                isOpen={entry.id === openId}
                // An empty id keeps all of them closed.
                onToggle={() => setChosenId(entry.id === openId ? '' : entry.id)}
                onReuse={(text) =>
                  onDraft({
                    languageId: entry.languageId,
                    sources: { ...sources, [entry.languageId]: text },
                    submitted: text,
                  })
                }
              />
            ))}
          </ul>
        </>
      )}
    </>
  );
}
