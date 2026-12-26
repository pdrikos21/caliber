import type { Assessment } from '../api/types';
import { PercentSetting } from './PercentSetting';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

/** Decides whether the solutions of the candidates are compared with each other. */
export function SimilaritySetting({ assessment: { id, similarityFrom }, onChange }: Props) {
  return (
    <PercentSetting
      title="Similar solutions"
      path={`assessments/${id}/similarity`}
      current={similarityFrom}
      switchLabel="Compare the solutions of finished candidates with each other"
      percentLabel="Pairs from this percentage on"
      min={50}
      max={100}
      usual={70}
      onChange={onChange}
    >
      Candidates read about it before they start, so it only concerns those who start after you saved this. It is a hint for
      you to read both solutions. It never changes points.
    </PercentSetting>
  );
}
