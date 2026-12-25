import { Link } from 'react-router';

import type { Question } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { Problem } from '../components/Notice';
import { PageHeading } from '../components/PageHeading';
import { count } from '../domain/format';
import { useSubmit } from '../hooks/useSubmit';

/** Unsaved means that the page holds something that the server does not have. */
export type AnswerState = 'answered' | 'open' | 'unsaved';

const describe = ({ kind }: Question, state: AnswerState): string => {
  if (state === 'unsaved') {
    return kind === 'MultipleChoice' ? 'Your choice is not saved' : 'Your latest version is not submitted';
  }
  return state === 'answered' ? 'Answered' : 'Not answered';
};

interface Props {
  attemptId: string;
  questions: Question[];
  stateOf: (question: Question) => AnswerState;
  onFinish: () => Promise<void>;
}

/** The last look before handing in. It shows what is missing, because nobody can come back. */
export function HandIn({ attemptId, questions, stateOf, onFinish }: Props) {
  const [submission, run] = useSubmit();
  const missing = questions.filter((question) => stateOf(question) !== 'answered').length;
  return (
    <>
      <PageHeading title="Hand in">
        {missing === 0
          ? 'Every question has an answer.'
          : `${count(missing, 'question')} ${missing === 1 ? 'needs' : 'need'} another look.`}{' '}
        After handing in, you cannot change anything, even if there is time left.
      </PageHeading>
      <ul className="mt-8 max-w-[70ch] border-t border-line">
        {questions.map((question) => {
          const state = stateOf(question);
          return (
            <li key={question.id} className="flex flex-wrap items-baseline justify-between gap-x-6 border-b border-line py-3">
              <Link
                to={`/attempts/${attemptId}/questions/${question.position}`}
                className="underline underline-offset-4 hover:text-action"
              >
                {question.position}. {question.title}
              </Link>
              <span className={state === 'answered' ? 'text-muted' : 'text-limit'}>{describe(question, state)}</span>
            </li>
          );
        })}
      </ul>
      {submission.problem && (
        <div className="mt-8 max-w-[70ch]">
          <Problem>{submission.problem}</Problem>
        </div>
      )}
      <div className="mt-8 flex flex-wrap gap-4">
        <Button disabled={submission.isPending} onClick={() => void run(onFinish)}>
          Hand in now
        </Button>
        <ButtonLink look="quiet" to={`/attempts/${attemptId}/questions/1`}>
          Back to the questions
        </ButtonLink>
      </div>
    </>
  );
}
