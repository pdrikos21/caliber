import type { Assessment } from '../api/types';
import { PercentSetting } from './PercentSetting';

interface Props {
  assessment: Assessment;
  onChange: (assessment: Assessment) => void;
}

/** Decides what candidates hear about each other. */
export function ComparisonSetting({ assessment: { id, comparisonFrom }, onChange }: Props) {
  return (
    <PercentSetting
      title="What candidates hear"
      path={`assessments/${id}/comparison`}
      current={comparisonFrom}
      switchLabel="After finishing, tell them how many of the others they did better than"
      percentLabel="Only from this percentage on"
      min={50}
      max={95}
      usual={60}
      onChange={onChange}
    >
      Whoever is below it hears nothing, and no reason either. At least five people have to finish first.
    </PercentSetting>
  );
}
