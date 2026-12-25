import { useState } from 'react';

import type { Assessment } from '../api/types';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { Field } from './Field';
import { CheckField } from './FormFields';
import { Problem } from './Notice';

/** What the form proposes when a company switches it on. */
const USUAL_PERCENT = 60;

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

/** Decides what candidates hear about each other. Possible at any time, because it changes no points. */
export function ComparisonSetting({ assessment: { id, comparisonFrom }, onChange }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [isOn, setOn] = useState(comparisonFrom !== null);
  const [percent, setPercent] = useState(String(comparisonFrom ?? USUAL_PERCENT));
  const from = isOn ? Number(percent) : null;

  const save = () =>
    run(async () => onChange(await api.send<Assessment>('PUT', `assessments/${id}/comparison`, { from })));

  return (
    <section aria-label="What candidates hear" className="mt-12">
      <h2 className="text-lg font-semibold">What candidates hear</h2>
      <form
        className="mt-3 max-w-[70ch]"
        onSubmit={(event) => {
          event.preventDefault();
          void save();
        }}
      >
        <CheckField
          label="After finishing, tell them how many of the others they did better than"
          checked={isOn}
          onChange={(event) => setOn(event.target.checked)}
        />
        {isOn && (
          <div className="mt-4">
            <div className="max-w-64">
              <Field
                name="from"
                label="Only from this percentage on"
                type="number"
                min={50}
                max={95}
                required
                hint="From 50 to 95."
                value={percent}
                onChange={(event) => setPercent(event.target.value)}
              />
            </div>
            <p className="mt-2 text-sm text-muted">
              Whoever is below it hears nothing, and no reason either. At least five people have to finish first.
            </p>
          </div>
        )}
        {submission.problem && (
          <div className="mt-4">
            <Problem>{submission.problem}</Problem>
          </div>
        )}
        {/* Without a change there is nothing to save. */}
        {from !== comparisonFrom && (
          <div className="mt-4">
            <Button type="submit" look="quiet" disabled={submission.isPending}>
              Save this setting
            </Button>
          </div>
        )}
      </form>
    </section>
  );
}
