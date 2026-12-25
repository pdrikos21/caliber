import { useCallback, useRef, useState } from 'react';
import { useParams } from 'react-router';

import type { Assessment, QuestionSummary } from '../api/types';
import { ButtonLink } from '../components/Button';
import { Field } from '../components/Field';
import { LoadedContent } from '../components/LoadedContent';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { QuestionSearch } from '../components/QuestionSearch';
import { MAX_MINUTES, MAX_POINTS, describeTime } from '../domain/assessments';
import { count } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';

/** Chooses questions for a draft. */
export function AddQuestionsPage() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(() => api.send<Assessment>('GET', `assessments/${id}`), [api, id]);
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {(assessment) => <Chooser first={assessment} />}
    </LoadedContent>
  );
}

function Chooser({ first }: { first: Assessment }) {
  const { api } = useSession();
  const [assessment, setAssessment] = useState(first);
  const [submission, run] = useSubmit();
  const [points, setPoints] = useState('10');
  const [minutes, setMinutes] = useState('10');
  const worth = useRef<HTMLFormElement>(null);
  const { id, title, isTimedPerQuestion, questions, totalPoints } = assessment;

  const add = ({ id: problemId }: QuestionSummary) => {
    // The browser shows at the field what is wrong with a number.
    if (worth.current?.reportValidity()) {
      void run(async () =>
        setAssessment(
          await api.send<Assessment>('POST', `assessments/${id}/questions`, {
            problemId,
            points: Number(points),
            minutes: isTimedPerQuestion ? Number(minutes) : null,
          }),
        ),
      );
    }
  };

  /** The last column: already in, a button, or why there is none. */
  const place = (question: QuestionSummary) => {
    if (questions.some(({ problemId }) => problemId === question.id)) {
      return <span className="text-muted">Added</span>;
    }
    // The sandbox for SQL does not exist yet, so no answer could be judged.
    return question.kind === 'Sql' ? (
      <span className="text-muted">SQL cannot be judged yet</span>
    ) : (
      <button
        type="button"
        aria-label={`Add ${question.title}`}
        onClick={() => add(question)}
        className="text-action underline underline-offset-4"
      >
        Add
      </button>
    );
  };

  return (
    <>
      <PageHeading title={`Add questions to "${title}"`}>
        A question that you add gets the points{isTimedPerQuestion && ' and minutes'} below. You can change every question
        later.
      </PageHeading>
      <form
        ref={worth}
        className="mt-8 grid max-w-xl gap-6 sm:grid-cols-2"
        // Enter in a field must not reload the page. The buttons in the table do the work.
        onSubmit={(event) => event.preventDefault()}
      >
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
        {isTimedPerQuestion && (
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
      </form>
      {/* Stays in view, because the list below can be long. */}
      <div className="sticky top-0 z-10 mt-4 flex flex-wrap items-center gap-x-6 gap-y-3 border-b border-line bg-page py-3">
        <p role="status">
          {count(questions.length, 'question')}, {count(totalPoints, 'point')}. {describeTime(assessment)}.
        </p>
        <ButtonLink to={`/assessments/${id}`}>Done</ButtonLink>
        {submission.problem && (
          <div className="w-full max-w-[70ch]">
            <Problem>{submission.problem}</Problem>
          </div>
        )}
      </div>
      <QuestionSearch withOwner action={place} />
    </>
  );
}
