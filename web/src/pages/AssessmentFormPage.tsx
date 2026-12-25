import { useCallback, useState } from 'react';
import { useNavigate, useParams } from 'react-router';

import type { Assessment, CatalogueLanguage } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { Field } from '../components/Field';
import { LanguageChoice } from '../components/LanguageChoice';
import { LoadedContent } from '../components/LoadedContent';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { MAX_MINUTES, MIN_DURATION, limitOf, tickedOf } from '../domain/assessments';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';

/** Title, time and languages: of a new assessment, or of a draft. */
export function AssessmentFormPage() {
  const { id } = useParams();
  const { api } = useSession();
  const load = useCallback(
    () =>
      Promise.all([
        api.send<CatalogueLanguage[]>('GET', 'languages'),
        id ? api.send<Assessment>('GET', `assessments/${id}`) : null,
      ]),
    [api, id],
  );
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {([languages, assessment]) => (
        <SettingsForm
          assessment={assessment}
          languages={languages.filter((language) => language.isEnabled && language.kind === 'Stdio')}
        />
      )}
    </LoadedContent>
  );
}

interface FormProps {
  /** Null for a new one. */
  assessment: Assessment | null;
  /** Languages for programs that can be chosen right now. */
  languages: CatalogueLanguage[];
}

function SettingsForm({ assessment, languages }: FormProps) {
  const { api } = useSession();
  const navigate = useNavigate();
  const [submission, run] = useSubmit();
  const [title, setTitle] = useState(assessment?.title ?? '');
  const [isTimedPerQuestion, setTimedPerQuestion] = useState(assessment?.isTimedPerQuestion ?? false);
  // The sum of the times per question is no proposal for one time for everything.
  const [minutes, setMinutes] = useState(
    assessment && !assessment.isTimedPerQuestion ? String(assessment.durationMinutes) : '60',
  );
  const [ticked, setTicked] = useState(() => tickedOf(assessment?.languageIds ?? [], languages));

  const save = () =>
    run(async () => {
      const settings = {
        title,
        durationMinutes: isTimedPerQuestion ? null : Number(minutes),
        languageIds: limitOf(ticked, languages),
      };
      const saved = assessment
        ? await api.send<Assessment>('PUT', `assessments/${assessment.id}`, { ...settings, stamp: assessment.stamp })
        : await api.send<Assessment>('POST', 'assessments', settings);
      await navigate(`/assessments/${saved.id}`);
    });

  return (
    <>
      <PageHeading title={assessment ? `Change "${assessment.title}"` : 'New assessment'}>
        {!assessment && 'It starts as a draft that only your company sees. The questions come next.'}
      </PageHeading>
      <form
        className="mt-8 grid max-w-3xl gap-10"
        onSubmit={(event) => {
          event.preventDefault();
          void save();
        }}
      >
        <Field
          name="title"
          label="Title"
          hint="Candidates see it."
          required
          maxLength={200}
          value={title}
          problem={submission.fields['title']}
          onChange={(event) => setTitle(event.target.value)}
        />
        <fieldset>
          <legend className="text-lg font-semibold">Time</legend>
          <div className="mt-3 grid gap-3">
            <TimeOption
              label="One time for all questions"
              hint="All questions are open, and candidates divide the time as they like."
              isChosen={!isTimedPerQuestion}
              onChoose={() => setTimedPerQuestion(false)}
            />
            {!isTimedPerQuestion && (
              <div className="ml-7 max-w-48">
                <Field
                  name="durationMinutes"
                  label="Minutes"
                  type="number"
                  min={MIN_DURATION}
                  max={MAX_MINUTES}
                  required
                  hint={`From ${MIN_DURATION} to ${MAX_MINUTES}.`}
                  value={minutes}
                  onChange={(event) => setMinutes(event.target.value)}
                />
              </div>
            )}
            <TimeOption
              label="A time for each question"
              hint="The questions come one after the other, without a way back. You set the minutes when you add them."
              isChosen={isTimedPerQuestion}
              onChoose={() => setTimedPerQuestion(true)}
            />
          </div>
        </fieldset>
        <div>
          <LanguageChoice
            legend="Languages for programs"
            hint="Candidates can use the ticked ones, as far as a question offers them."
            languages={languages}
            chosen={ticked}
            onChange={setTicked}
          />
          {ticked.length === 0 && <p className="mt-3 text-limit">Tick at least one language.</p>}
        </div>
        {submission.problem && <Problem>{submission.problem}</Problem>}
        <div className="flex flex-wrap gap-4">
          <Button type="submit" disabled={submission.isPending || ticked.length === 0}>
            {assessment ? 'Save' : 'Create draft'}
          </Button>
          <ButtonLink look="quiet" to={assessment ? `/assessments/${assessment.id}` : '/assessments'}>
            Cancel
          </ButtonLink>
        </div>
      </form>
    </>
  );
}

interface OptionProps {
  label: string;
  hint: string;
  isChosen: boolean;
  onChoose: () => void;
}

function TimeOption({ label, hint, isChosen, onChoose }: OptionProps) {
  return (
    <label className="flex cursor-pointer items-baseline gap-3">
      <input type="radio" name="time" checked={isChosen} onChange={onChoose} className="translate-y-0.5 accent-action" />
      <span>
        {label}
        <span className="block text-sm text-muted">{hint}</span>
      </span>
    </label>
  );
}
