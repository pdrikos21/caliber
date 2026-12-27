import { useState, type ReactNode } from 'react';

import type { Assessment } from '../api/types';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { Field } from './Field';
import { CheckField } from './FormFields';
import { Problem } from './Notice';

interface Props {
  title: string;
  /** Address of the setting, below the one of the assessment. */
  path: `assessments/${string}`;
  /** How the api calls the number. A percentage starts "from" somewhere, and a time has "days". */
  field?: 'from' | 'days';
  /** What is stored now. Null means off. */
  current: number | null;
  /** The text next to the switch. */
  switchLabel: string;
  percentLabel: string;
  min: number;
  max: number;
  /** What the form proposes when a company switches it on. */
  usual: number;
  onChange: (assessment: Assessment) => void;
  /** Good to know, only shown while it is on. */
  children: ReactNode;
}

/** Something that an assessment does from a certain number on, or not at all. Possible at any time, because it changes no points. */
export function PercentSetting(props: Props) {
  const { title, path, current, switchLabel, percentLabel, min, max, usual, onChange, children, field = 'from' } = props;
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const [isOn, setOn] = useState(current !== null);
  const [percent, setPercent] = useState(String(current ?? usual));
  const from = isOn ? Number(percent) : null;

  const save = () => run(async () => onChange(await api.send<Assessment>('PUT', path, { [field]: from })));

  return (
    <section aria-label={title} className="mt-12">
      <h2 className="text-lg font-semibold">{title}</h2>
      <form
        className="mt-3 max-w-[70ch]"
        onSubmit={(event) => {
          event.preventDefault();
          void save();
        }}
      >
        <CheckField label={switchLabel} checked={isOn} onChange={(event) => setOn(event.target.checked)} />
        {isOn && (
          <div className="mt-4">
            <div className="max-w-64">
              <Field
                name={field}
                label={percentLabel}
                type="number"
                min={min}
                max={max}
                required
                hint={`From ${min} to ${max}.`}
                value={percent}
                onChange={(event) => setPercent(event.target.value)}
              />
            </div>
            <p className="mt-2 text-sm text-muted">{children}</p>
          </div>
        )}
        {submission.problem && (
          <div className="mt-4">
            <Problem>{submission.problem}</Problem>
          </div>
        )}
        {/* Without a change there is nothing to save. */}
        {from !== current && (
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
