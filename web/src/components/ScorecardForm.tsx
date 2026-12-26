import { useId, useState } from 'react';

import type { Criterion, Review } from '../api/types';
import { MAX_COMMENT_LENGTH } from '../domain/reviews';
import { useSubmit } from '../hooks/useSubmit';
import { Button } from './Button';
import { TextAreaField } from './FormFields';
import { Problem } from './Notice';

/** A scorecard as the api takes it, without the stamp. */
export interface ScorecardValues {
  grades: { criterionId: string; value: number }[];
  comment: string | null;
}

interface Props {
  review: Review;
  submitLabel: string;
  onSubmit: (values: ScorecardValues) => Promise<void>;
  onReload: () => void;
  /** Missing for the first scorecard, because there is nothing to go back to. */
  onCancel?: (() => void) | undefined;
}

/** One grade per criterion and a comment. A criterion that somebody cannot judge simply stays without a grade. */
export function ScorecardForm({ review, submitLabel, onSubmit, onReload, onCancel }: Props) {
  const { criteria, highestGrade, own } = review;
  const [submission, run] = useSubmit();
  const [grades, setGrades] = useState<(number | null)[]>(() => own?.grades ?? criteria.map(() => null));
  const [comment, setComment] = useState(own?.comment ?? '');
  const given = criteria.flatMap(({ id }, index) => (grades[index] ? [{ criterionId: id, value: grades[index] }] : []));
  return (
    <form
      aria-label="Your scorecard"
      className="mt-6 max-w-[70ch]"
      onSubmit={(event) => {
        event.preventDefault();
        void run(() => onSubmit({ grades: given, comment: comment.trim() || null }));
      }}
    >
      <h3 className="font-semibold">Your scorecard</h3>
      <p className="mt-1 text-sm text-muted">
        From 1 to {highestGrade}, where {highestGrade} is the best. Leave out what you cannot judge.
      </p>
      {criteria.map((criterion, index) => (
        <GradeField
          key={criterion.id}
          criterion={criterion}
          highestGrade={highestGrade}
          value={grades[index] ?? null}
          onChange={(value) => setGrades(grades.map((old, place) => (place === index ? value : old)))}
        />
      ))}
      <div className="mt-6">
        <TextAreaField
          label="Comment"
          hint="Colleagues see it once they have handed in as well. The candidate never sees it in Caliber."
          rows={4}
          maxLength={MAX_COMMENT_LENGTH}
          value={comment}
          onChange={(event) => setComment(event.target.value)}
        />
      </div>
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-5 flex flex-wrap items-center gap-3">
        <Button type="submit" disabled={submission.isPending || given.length === 0}>
          {submitLabel}
        </Button>
        {onCancel && (
          <Button look="quiet" onClick={onCancel}>
            Cancel
          </Button>
        )}
        {(submission.code === 'conflict' || submission.code === 'scorecard.decided') && (
          <Button look="quiet" onClick={onReload}>
            Show the latest state
          </Button>
        )}
        {given.length === 0 && <span className="text-sm text-muted">Give at least one grade.</span>}
      </div>
    </form>
  );
}

interface GradeProps {
  criterion: Criterion;
  highestGrade: number;
  value: number | null;
  onChange: (value: number | null) => void;
}

/** The grades of one criterion side by side. The arrow keys move between them, as in every group of this kind. */
function GradeField({ criterion: { name, hint }, highestGrade, value, onChange }: GradeProps) {
  const id = useId();
  const choices = [...Array.from({ length: highestGrade }, (_, index) => index + 1), null];
  return (
    <fieldset className="mt-5" aria-describedby={hint ? `${id}-hint` : undefined}>
      <legend className="font-semibold">{name}</legend>
      {hint && (
        <p id={`${id}-hint`} className="text-sm text-muted">
          {hint}
        </p>
      )}
      <div className="mt-2 flex flex-wrap gap-2">
        {choices.map((choice) => (
          <label
            key={choice ?? 'none'}
            className={`cursor-pointer rounded-panel border border-muted bg-surface px-3 py-1.5 text-center hover:bg-raised has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-action ${
              // "No grade" is where everything starts, so it must not look like a choice that somebody made.
              choice === null ? 'text-muted has-checked:bg-raised has-checked:text-ink' : 'has-checked:border-action has-checked:bg-action has-checked:text-page'
            }`}
          >
            <input type="radio" name={id} checked={value === choice} onChange={() => onChange(choice)} className="sr-only" />
            <span className={choice === null ? '' : 'font-mono'}>{choice ?? 'No grade'}</span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}
