import { useState } from 'react';

import type { Assessment } from '../api/types';
import { count } from '../domain/format';
import {
  EXAMPLE,
  MAX_CRITERIA,
  MAX_HINT_LENGTH,
  MAX_NAME_LENGTH,
  MAX_WEIGHT,
  SCALE,
  draftsOf,
  movedUp,
  shareOf,
  type CriterionDraft,
} from '../domain/reviews';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { Field } from './Field';
import { Problem } from './Notice';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
  onReload: () => void;
}

/** What interviewers judge, besides the points of the tests. It can change until the first scorecard. */
export function CriteriaSetting(props: Props) {
  const { areCriteriaFixed } = props.assessment;
  return (
    <section aria-label="What interviewers judge" className="mt-12">
      <h2 className="text-lg font-semibold">What interviewers judge</h2>
      <p className="mt-1 max-w-[70ch] text-sm text-muted">
        Things that no test can measure. The grades stand next to the points and never change them.{' '}
        {areCriteriaFixed
          ? 'The first scorecard is there, so the criteria stay as they are, and all candidates are judged by the same ones.'
          : 'You can change the criteria until somebody hands in the first scorecard. After that they are fixed.'}
      </p>
      {areCriteriaFixed ? <FixedCriteria assessment={props.assessment} /> : <CriteriaForm {...props} />}
    </section>
  );
}

function FixedCriteria({ assessment: { criteria, highestGrade } }: { assessment: Assessment }) {
  const weights = criteria.map(({ weight }) => weight);
  return (
    <>
      <p className="mt-4">Grades from 1 to {highestGrade}, where {highestGrade} is the best.</p>
      <ul className="mt-3 max-w-[70ch] border-t border-line">
        {criteria.map(({ id, name, weight, hint }) => (
          <li key={id} className="border-b border-line py-2">
            <span className="flex flex-wrap justify-between gap-x-6">
              {name} <span className="font-mono text-muted">{shareOf(weight, weights)}%</span>
            </span>
            {hint && <span className="block text-sm text-muted">{hint}</span>}
          </li>
        ))}
      </ul>
    </>
  );
}

function CriteriaForm({ assessment, onChange, onReload }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [lines, setLines] = useState(() => draftsOf(assessment.criteria));
  const [scale, setScale] = useState(String(assessment.highestGrade));
  const weights = lines.map(({ weight }) => Number(weight));
  const wanted = lines.map(({ name, weight, hint }) => ({ name: name.trim(), weight: Number(weight), hint: hint.trim() || null }));
  const isChanged =
    Number(scale) !== assessment.highestGrade ||
    JSON.stringify(wanted) !== JSON.stringify(assessment.criteria.map(({ name, weight, hint }) => ({ name, weight, hint })));

  const change = (key: number, changes: Partial<CriterionDraft>) =>
    setLines(lines.map((line) => (line.key === key ? { ...line, ...changes } : line)));
  const add = () =>
    setLines([...lines, { key: Math.max(-1, ...lines.map(({ key }) => key)) + 1, name: '', weight: '10', hint: '' }]);
  const save = () =>
    run(async () => {
      const saved = await api.send<Assessment>('PUT', `assessments/${assessment.id}/criteria`, {
        stamp: assessment.stamp,
        highestGrade: Number(scale),
        criteria: wanted,
      });
      setLines(draftsOf(saved.criteria));
      onChange(saved);
    });

  return (
    <form
      className="mt-4 max-w-3xl"
      onSubmit={(event) => {
        event.preventDefault();
        void save();
      }}
    >
      {lines.length === 0 && <p>Nobody gives grades in this assessment.</p>}
      <ol>
        {lines.map((line, index) => {
          const share = shareOf(weights[index]!, weights);
          return (
            <li key={line.key} className="border-b border-line py-5">
              <fieldset>
                <legend className="sr-only">Criterion {index + 1}</legend>
                <div className="grid gap-x-6 gap-y-3 sm:grid-cols-[1fr_9rem]">
                  <Field
                    name={`name-${line.key}`}
                    label={`Criterion ${index + 1}`}
                    required
                    maxLength={MAX_NAME_LENGTH}
                    value={line.name}
                    onChange={(event) => change(line.key, { name: event.target.value })}
                  />
                  <Field
                    name={`weight-${line.key}`}
                    label={`Weight ${index + 1}`}
                    type="number"
                    min={1}
                    max={MAX_WEIGHT}
                    required
                    hint={share === null ? `From 1 to ${MAX_WEIGHT}.` : `Counts ${share}%.`}
                    value={line.weight}
                    onChange={(event) => change(line.key, { weight: event.target.value })}
                  />
                </div>
                <div className="mt-3">
                  <Field
                    name={`hint-${line.key}`}
                    label={`What to look for ${index + 1}`}
                    hint="Optional. Interviewers read it above the grades."
                    maxLength={MAX_HINT_LENGTH}
                    value={line.hint}
                    onChange={(event) => change(line.key, { hint: event.target.value })}
                  />
                </div>
                <div className="mt-3 flex flex-wrap gap-3">
                  {index > 0 && (
                    <Button look="quiet" aria-label={`Move criterion ${index + 1} up`} onClick={() => setLines(movedUp(lines, index))}>
                      Move up
                    </Button>
                  )}
                  <Button
                    look="quiet"
                    aria-label={`Remove criterion ${index + 1}`}
                    onClick={() => setLines(lines.filter(({ key }) => key !== line.key))}
                  >
                    Remove
                  </Button>
                </div>
              </fieldset>
            </li>
          );
        })}
      </ol>
      <div className="mt-5 flex flex-wrap items-center gap-3">
        {lines.length < MAX_CRITERIA ? (
          <Button look="quiet" onClick={add}>
            Add a criterion
          </Button>
        ) : (
          <p className="text-sm text-muted">These are {count(MAX_CRITERIA, 'criterion', 'criteria')}, and more are not possible.</p>
        )}
        {lines.length === 0 && (
          <Button look="quiet" onClick={() => setLines(EXAMPLE)}>
            Start with an example
          </Button>
        )}
      </div>
      {lines.length > 0 && (
        <div className="mt-6 max-w-64">
          <Field
            name="scale"
            label="Best grade"
            type="number"
            min={SCALE.min}
            max={SCALE.max}
            required
            hint={`From ${SCALE.min} to ${SCALE.max}. The lowest grade is always 1.`}
            value={scale}
            onChange={(event) => setScale(event.target.value)}
          />
        </div>
      )}
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-4 flex flex-wrap gap-3">
        {/* Without a change there is nothing to save. */}
        {isChanged && (
          <Button type="submit" look="quiet" disabled={submission.isPending}>
            Save the criteria
          </Button>
        )}
        {(submission.code === 'conflict' || submission.code === 'criterion.fixed') && (
          <Button look="quiet" onClick={onReload}>
            Show the latest state
          </Button>
        )}
      </div>
    </form>
  );
}
