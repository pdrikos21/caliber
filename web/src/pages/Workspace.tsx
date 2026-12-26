import { useCallback } from 'react';
import { Navigate, useMatch, useParams } from 'react-router';

import type { Recorder } from '../activity/recorder';
import type { Answers, Question } from '../api/types';
import { ButtonLink } from '../components/Button';
import { ChoiceQuestion } from '../components/ChoiceQuestion';
import { CloseQuestion } from '../components/CloseQuestion';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { ProgramAnswer } from '../components/ProgramAnswer';
import { ProgramTask } from '../components/ProgramTask';
import { Prose } from '../components/Prose';
import { QuestionNav } from '../components/QuestionNav';
import { TimeLeft } from '../components/TimeLeft';
import { isUnsubmitted } from '../domain/drafts';
import { count } from '../domain/format';
import { countdownOf, type TimedAttempt } from '../domain/time';
import { useChoices } from '../hooks/useChoices';
import { useDrafts } from '../hooks/useDrafts';
import { useLoad } from '../hooks/useLoad';
import { useRecorder } from '../hooks/useRecorder';
import { useSubmissions } from '../hooks/useSubmissions';
import { useSession } from '../session/session';
import { HandIn, type AnswerState } from './HandIn';

interface Props {
  attempt: TimedAttempt;
  /** Asks the server where the attempt is, for example when the time is over. */
  onRefresh: () => void;
  /** Closes a question for good. Only with a time per question. */
  onCloseQuestion: (questionId: string) => Promise<void>;
  /** Hands in. */
  onFinish: () => Promise<void>;
}

/**
 * Where a candidate works: the clock on top, the questions on the left, one of them in the middle.
 * With a time per question, there is only the open one.
 */
export function Workspace(props: Props) {
  const { recordsEvents, recordsWriting } = props.attempt;
  const countdown = countdownOf(props.attempt);
  // Here and not further down, because it outlives every single question.
  const recorder = useRecorder(props.attempt);
  const recorded = [recordsEvents && 'leaving the page and pasting', recordsWriting && 'every change in the editor'];
  return (
    <>
      {/* It stays in sight while a long question scrolls. */}
      <div className="sticky top-0 z-10 -mt-10 mb-8 border-b border-line bg-page py-3">
        <TimeLeft key={countdown.id} countdown={countdown} onOver={props.onRefresh} />
        {recorder && <p className="mt-1 text-sm text-muted">Recorded: {recorded.filter(Boolean).join(', and ')}.</p>}
      </div>
      {/* The api sends only what is open. So the next question is a new start, with a load of its own. */}
      <OpenWork key={`work ${countdown.id}`} {...props} recorder={recorder} />
    </>
  );
}

interface WorkProps extends Props {
  recorder: Recorder | null;
}

/** Loads what is open right now, and what was answered before. */
function OpenWork(props: WorkProps) {
  const { api } = useSession();
  const { id } = props.attempt;
  const load = useCallback(
    () =>
      Promise.all([
        api.send<Question[]>('GET', `attempts/${id}/questions`),
        api.send<Answers>('GET', `attempts/${id}/answers`),
      ]),
    [api, id],
  );
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {([questions, answers]) => <Questions {...props} questions={questions} answers={answers} />}
    </LoadedContent>
  );
}

/** A new question starts at its top, however far down the last one was. */
const scrollToTop = (article: HTMLElement | null) => {
  if (article) {
    document.documentElement.scrollTop = 0;
  }
};

interface QuestionsProps extends WorkProps {
  /** The open questions. */
  questions: Question[];
  /** What was answered before this page was opened. */
  answers: Answers;
}

/** Holds the answers, so they stay while the candidate walks from question to question. */
function Questions({ attempt, questions, answers, recorder, onRefresh, onCloseQuestion, onFinish }: QuestionsProps) {
  const { id: attemptId, questionCount, openQuestion } = attempt;
  const { position } = useParams();
  const isHandingIn = useMatch('/attempts/:id/hand-in') !== null;
  const [choices, choose] = useChoices(attemptId, answers.choices, onRefresh);
  const [drafts, changeDraft] = useDrafts(attemptId, questions);
  const [submissions, submit] = useSubmissions(attemptId, answers.submissions);

  const stateOf = ({ id, languages }: Question): AnswerState => {
    const choice = choices[id];
    if (isUnsubmitted(drafts[id], languages) || (choice && choice.status !== 'saved')) {
      return 'unsaved';
    }
    return choice || submissions.some(({ questionId }) => questionId === id) ? 'answered' : 'open';
  };
  if (isHandingIn && !openQuestion) {
    return <HandIn attemptId={attemptId} questions={questions} stateOf={stateOf} onFinish={onFinish} />;
  }
  const index = questions.findIndex((question) => String(question.position) === position);
  const question = questions[index];

  if (!question) {
    // Without a number, or with one that is not open, the first of the open questions is shown.
    return <Navigate to={`/attempts/${attemptId}/questions/${questions[0]!.position}`} replace />;
  }
  const answered = new Set([
    ...submissions.map(({ questionId }) => questionId),
    ...Object.keys(choices).filter((questionId) => choices[questionId]?.status === 'saved'),
  ]);
  const next = questions[index + 1];
  return (
    <div className={openQuestion ? '' : 'grid gap-10 lg:grid-cols-[16rem_1fr] lg:gap-16'}>
      {!openQuestion && <QuestionNav attemptId={attemptId} questions={questions} answered={answered} />}
      {/* With a key of its own, nothing of the last question is left when the next one opens. */}
      <article key={question.id} ref={scrollToTop} className="min-w-0">
        <PageHeading title={question.title}>
          Question {question.position} of {questionCount}, {count(question.points, 'point')}
        </PageHeading>
        <div className="mt-8">
          <Prose text={question.statement} />
        </div>
        {question.kind === 'MultipleChoice' ? (
          <ChoiceQuestion
            question={question}
            choice={choices[question.id]}
            onChoose={(optionId) => choose(question.id, optionId)}
          />
        ) : (
          <>
            <ProgramTask question={question} />
            <ProgramAnswer
              question={question}
              draft={drafts[question.id]!}
              recorder={recorder}
              onDraft={(changes) => changeDraft(question.id, changes)}
              submissions={submissions.filter(({ questionId }) => questionId === question.id)}
              onSubmit={async (languageId, source) => {
                await submit(question.id, languageId, source);
                changeDraft(question.id, { submitted: source });
              }}
            />
          </>
        )}
        {openQuestion && (
          <CloseQuestion
            isLast={question.position === questionCount}
            isUnsaved={stateOf(question) === 'unsaved'}
            isProgram={question.kind !== 'MultipleChoice'}
            onClose={() => onCloseQuestion(question.id)}
          />
        )}
        {next && (
          <div className="mt-10">
            <ButtonLink look="quiet" to={`/attempts/${attemptId}/questions/${next.position}`}>
              Next question
            </ButtonLink>
          </div>
        )}
      </article>
    </div>
  );
}
