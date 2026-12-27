import { useState } from 'react';

import type { Assessment } from '../api/types';
import { formatDay } from '../domain/format';
import { PercentSetting } from './PercentSetting';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

/** Decides whether and when everything about a candidate is deleted. */
export function RetentionSetting({ assessment: { id, deletesAfterDays, deletesFrom }, onChange }: Props) {
  const [now] = useState(() => Date.now());
  return (
    <PercentSetting
      title="Deleting data"
      path={`assessments/${id}/retention`}
      field="days"
      current={deletesAfterDays}
      switchLabel="Delete everything about a candidate some days after the end"
      percentLabel="Days after the end"
      min={1}
      max={730}
      usual={180}
      onChange={onChange}
    >
      Answers, recordings, opinions, decisions and notes go away for good. Save a report of whoever you still need. The days count
      from the moment a candidate finishes, or from the end of an invitation that nobody used. Candidates read the number before
      they start and can rely on it, so a longer time only concerns those who start later.{' '}
      {deletesFrom !== null && Date.parse(deletesFrom) > now
        ? `This setting deletes nothing before ${formatDay(deletesFrom)}, so you can still correct it.`
        : 'After you switch it on or make the time shorter, nothing is deleted for a week.'}
    </PercentSetting>
  );
}
