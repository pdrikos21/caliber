import { ButtonLink } from '../components/Button';
import { PageHeading } from '../components/PageHeading';
import { QuestionSearch } from '../components/QuestionSearch';
import { useSession } from '../session/session';

/** All questions that the person can use, and the way to a new one. */
export function QuestionsPage() {
  const { state } = useSession();
  const isAdmin = state.status === 'signedIn' && state.account.role === 'Admin';
  return (
    <>
      <PageHeading title={isAdmin ? 'Public library' : 'Questions'}>
        {isAdmin
          ? 'Every company can use these questions. Only you can change them.'
          : 'Your own questions, and the public library that every company can use.'}
      </PageHeading>
      <div className="mt-6 flex flex-wrap gap-3">
        <ButtonLink to="/questions/new/code">New program question</ButtonLink>
        <ButtonLink to="/questions/new/sql" look="quiet">
          New SQL question
        </ButtonLink>
        <ButtonLink to="/questions/new/choice" look="quiet">
          New multiple choice question
        </ButtonLink>
      </div>
      <QuestionSearch withOwner={!isAdmin} />
    </>
  );
}
