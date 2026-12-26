import { useRef, useState } from 'react';

import type { Question } from '../api/types';
import { loadDraft, saveDraft, type Draft } from '../domain/drafts';

/** The drafts of all questions for a program or a query, by the id of the question. Every change is stored at once. */
export function useDrafts(
  attemptId: string,
  questions: Question[],
): [Readonly<Record<string, Draft>>, change: (questionId: string, changes: Partial<Draft>) => void] {
  const [drafts, setDrafts] = useState<Record<string, Draft>>(() =>
    Object.fromEntries(
      questions
        .filter(({ languages }) => languages.length > 0)
        .map(({ id, languages }) => {
          const known = loadDraft(attemptId, id);
          // A language that no longer exists would leave the editor without a choice.
          const isUsable = known !== null && languages.some((language) => language.id === known.languageId);
          const given = Object.fromEntries(
            languages.flatMap((language) => (language.starterCode ? [[language.id, language.starterCode]] : [])),
          );
          return [
            id,
            isUsable
              ? { ...known, sources: { ...given, ...known.sources } }
              : {
                  // A language with given code first, or a candidate might never see it.
                  languageId: (languages.find((language) => language.starterCode) ?? languages[0]!).id,
                  sources: given,
                  submitted: '',
                },
          ];
        }),
    ),
  );

  /** The newest drafts. An answer of the server may arrive after more has been typed. */
  const latest = useRef(drafts);

  const change = (questionId: string, changes: Partial<Draft>) => {
    const next = { ...latest.current[questionId]!, ...changes };
    saveDraft(attemptId, questionId, next);
    latest.current = { ...latest.current, [questionId]: next };
    setDrafts(latest.current);
  };

  return [drafts, change];
}
