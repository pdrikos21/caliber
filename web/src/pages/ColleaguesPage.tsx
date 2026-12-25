import { ColleagueInvitations } from '../components/ColleagueInvitations';
import { PageHeading } from '../components/PageHeading';

/** A recruiter brings colleagues in. */
export function ColleaguesPage() {
  return (
    <>
      <PageHeading title="Colleagues">
        Every recruiter of your company sees and changes the same assessments, questions and results.
      </PageHeading>
      <ColleagueInvitations canInvite />
    </>
  );
}
