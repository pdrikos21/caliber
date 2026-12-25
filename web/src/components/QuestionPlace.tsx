import { useCallback, useState } from 'react';

import type { Assessment, AssessmentQuestion, AuthoredQuestion, CatalogueLanguage } from '../api/types';
import { MAX_MINUTES, MAX_POINTS, limitOf, tickedOf } from '../domain/assessments';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { Button } from './Button';
import { Field } from './Field';
import { LanguageChoice } from './LanguageChoice';
import { LoadedContent } from './LoadedContent';

/** What is special about a question in one assessment, as the api takes it. */
export interface QuestionChange {
  points: number;
  minutes: number | null;
  languageIds: string[];
}

interface Props {
  assessment: Assessment;
  question: AssessmentQuestion;
  languages: CatalogueLanguage[];
  isPending: boolean;
  onSave: (change: QuestionChange) => void;
  onCancel: () => void;
}

/** Loads the languages that a question offers, then shows the form for it. */
export function QuestionPlace(props: Props) {
  const { api } = useSession();
  const { problemId, version, kind } = props.question;
  const load = useCallback(
    async () =>
      // An older version may offer other languages than the newest one. Only programs have a choice.
      kind === 'Stdio'
        ? (await api.send<AuthoredQuestion>('GET', `problems/${problemId}/versions/${version}`)).languageIds
        : [],
    [api, problemId, version, kind],
  );
  const [offered, reload] = useLoad(load);
  return (
    <LoadedContent content={offered} reload={reload}>
      {(ids) => <PlaceForm {...props} offered={props.languages.filter(({ id, isEnabled }) => isEnabled && ids.includes(id))} />}
    </LoadedContent>
  );
}

function PlaceForm({ assessment, question, offered, isPending, onSave, onCancel }: Props & { offered: CatalogueLanguage[] }) {
  const [points, setPoints] = useState(String(question.points));
  const [minutes, setMinutes] = useState(String(question.minutes ?? ''));
  const [ticked, setTicked] = useState(() => tickedOf(question.languageIds, offered));
  const isProgram = question.kind === 'Stdio';
  const excluded = offered.filter(({ id }) => assessment.languageIds.length > 0 && !assessment.languageIds.includes(id));

  return (
    <form
      aria-label={`Change question ${question.position}`}
      className="mt-4 border-l border-line pl-6"
      onSubmit={(event) => {
        event.preventDefault();
        onSave({
          points: Number(points),
          minutes: minutes ? Number(minutes) : null,
          languageIds: isProgram ? limitOf(ticked, offered) : [],
        });
      }}
    >
      <div className="grid max-w-xl gap-6 sm:grid-cols-2">
        <Field
          name="points"
          label="Points"
          type="number"
          min={1}
          max={MAX_POINTS}
          required
          value={points}
          onChange={(event) => setPoints(event.target.value)}
        />
        {assessment.isTimedPerQuestion && (
          <Field
            name="minutes"
            label="Minutes"
            type="number"
            min={1}
            max={MAX_MINUTES}
            required
            value={minutes}
            onChange={(event) => setMinutes(event.target.value)}
          />
        )}
      </div>
      {isProgram && (
        <div className="mt-4">
          <LanguageChoice
            legend="Languages for this question"
            hint={
              excluded.length > 0
                ? `The assessment does not allow ${excluded.map(({ displayName }) => displayName).join(', ')}, whatever you tick here.`
                : 'Only languages that the question offers.'
            }
            languages={offered}
            chosen={ticked}
            onChange={setTicked}
          />
          {ticked.length === 0 && <p className="mt-3 text-limit">Tick at least one language.</p>}
        </div>
      )}
      <div className="mt-6 flex flex-wrap gap-3">
        <Button type="submit" disabled={isPending || (isProgram && ticked.length === 0)}>
          Save
        </Button>
        <Button look="quiet" onClick={onCancel}>
          Cancel
        </Button>
      </div>
    </form>
  );
}
