import { useState } from 'react';

import type { Assessment, CandidateInvitation } from '../api/types';
import { canGetTime, describeExtra, MAX_EXTRA_MINUTES, MAX_EXTRA_PERCENT, minutesWith } from '../domain/extraTime';
import { count, formatMoment } from '../domain/format';
import { useSubmit } from '../hooks/useSubmit';
import { useSession } from '../session/session';
import { Button } from './Button';
import { Field } from './Field';
import { Problem, Success } from './Notice';

interface Props {
  assessment: Assessment;
  invitation: CandidateInvitation;
  onChange: (invitation: CandidateInvitation) => void;
}

/** More time for one candidate, and who gave it. It stands next to the invitations, and not where people judge. */
export function ExtraTime({ assessment, invitation, onChange }: Props) {
  const { isTimedPerQuestion } = assessment;
  const { timeHistory } = invitation;
  return (
    // A narrow screen scrolls the table, and this stays in sight.
    <div className="sticky left-3 max-w-[min(70ch,calc(100vw-4rem))] pt-2 pb-4">
      {canGetTime(invitation) && <ExtraTimeForm assessment={assessment} invitation={invitation} onChange={onChange} />}
      {timeHistory.length > 0 && (
        <ul aria-label="Who gave extra time" className="mt-4 grid gap-1 text-sm text-muted">
          {timeHistory.map(({ givenAt, givenBy, ...extra }) => (
            <li key={givenAt}>
              {describeExtra(extra, isTimedPerQuestion)}, set by {givenBy} on {formatMoment(givenAt)}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function ExtraTimeForm({ assessment, invitation, onChange }: Props) {
  const { api } = useSession();
  const [submission, run] = useSubmit();
  const { id, attemptStatus, extraPercent, extraMinutes } = invitation;
  const [percent, setPercent] = useState(String(extraPercent));
  const [minutes, setMinutes] = useState(String(extraMinutes));
  const [isSaved, setSaved] = useState(false);
  const extra = { percent: Number(percent), minutes: Number(minutes) };
  const isRunning = attemptStatus === 'Running';
  const isChanged = extra.percent !== extraPercent || extra.minutes !== extraMinutes;
  const change = (set: (value: string) => void) => (value: string) => {
    set(value);
    setSaved(false);
  };

  const save = () =>
    run(async () => {
      onChange(await api.send<CandidateInvitation>('PUT', `assessments/${assessment.id}/invitations/${id}/extra-time`, extra));
      setSaved(true);
    });
  return (
    <form
      onSubmit={(event) => {
        event.preventDefault();
        void save();
      }}
    >
      <div className="grid items-start gap-6 sm:grid-cols-2">
        <Field
          name="percent"
          label="Percent more"
          type="number"
          // The clock runs, so the api would refuse less.
          min={isRunning ? extraPercent : 0}
          max={MAX_EXTRA_PERCENT}
          required
          hint="Rounded up to whole minutes."
          value={percent}
          onChange={(event) => change(setPercent)(event.target.value)}
        />
        <Field
          name="minutes"
          label={assessment.isTimedPerQuestion ? 'Minutes more per question' : 'Minutes more'}
          type="number"
          min={isRunning ? extraMinutes : 0}
          max={MAX_EXTRA_MINUTES}
          required
          hint="You can use both together."
          value={minutes}
          onChange={(event) => change(setMinutes)(event.target.value)}
        />
      </div>
      <p className="mt-4">
        That makes {count(minutesWith(assessment, extra), 'minute')} instead of {assessment.durationMinutes}.
      </p>
      <p className="mt-1 text-sm text-muted">
        {isRunning
          ? 'The clock runs, so you can only give more. The page of the candidate shows it within a minute.'
          : 'The candidate reads the own time before the start.'}{' '}
        Whoever judges the answers does not see it on the page of the candidate. Do not write the reason anywhere in Caliber,
        because it is often about health.
      </p>
      <div className="mt-4">
        <Button type="submit" look="quiet" disabled={submission.isPending || !isChanged}>
          Save the time
        </Button>
      </div>
      {isSaved && (
        <div className="mt-4">
          <Success>The time is saved.</Success>
        </div>
      )}
      {submission.problem && (
        <div className="mt-4">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
    </form>
  );
}
