import { useCallback } from 'react';
import { useParams } from 'react-router';

import type { Assessment, AssessmentQuestion, AttemptResult, CatalogueLanguage, QuestionResult } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { CandidateSubmission } from '../components/CandidateSubmission';
import { HowWritten } from '../components/HowWritten';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { StatusLabel } from '../components/StatusLabel';
import { WhileWorking } from '../components/WhileWorking';
import { ATTEMPT_STATUS } from '../domain/assessments';
import { formatMoment, formatPoints, formatSpan } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** The answers of one candidate with their points, question by question. */
export function CandidateResultPage() {
  const { id = '', attemptId = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(
    () =>
      Promise.all([
        api.send<AttemptResult>('GET', `results/${attemptId}`),
        api.send<Assessment>('GET', `assessments/${id}`),
        api.send<CatalogueLanguage[]>('GET', 'languages'),
      ]),
    [api, id, attemptId],
  );
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {([result, assessment, languages]) => (
        <>
          <PageHeading title={result.candidateName}>
            {result.candidateEmail}, &ldquo;{result.assessmentTitle}&rdquo;
          </PageHeading>
          <div className="mt-4 flex flex-wrap items-baseline gap-x-8 gap-y-2">
            <p className="font-mono text-2xl font-semibold">
              {formatPoints(result.score)} / {result.totalPoints}
            </p>
            <StatusLabel label={ATTEMPT_STATUS[result.status]} isActive={result.status === 'Running'} />
            {!result.isFinal && result.status !== 'Missed' && (
              <p className="text-limit">
                {result.status === 'Finished' ? 'An answer waits for its verdict, so the points can still grow.' : 'The points can still change.'}
              </p>
            )}
          </div>
          {result.startedAt && result.endsAt && (
            <p className="mt-2 text-muted">
              Started {formatMoment(result.startedAt)}
              {result.status === 'Finished' &&
                `, finished after ${formatSpan(Date.parse(result.endsAt) - Date.parse(result.startedAt))}`}
              .
            </p>
          )}
          <div className="mt-6 flex flex-wrap gap-3">
            <ButtonLink look="quiet" to={`/assessments/${id}/results`}>
              Back to all candidates
            </ButtonLink>
            <Button look="quiet" onClick={reload}>
              Refresh
            </Button>
          </div>
          <ol className="mt-10 grid gap-10">
            {result.questions.map((question) => (
              <Answer
                key={question.id}
                attemptId={attemptId}
                attempt={result}
                result={question}
                question={assessment.questions.find(({ id: known }) => known === question.id)}
                languages={languages}
                onRejudged={reload}
              />
            ))}
          </ol>
          {result.knowsOfEvents && <WhileWorking attemptId={attemptId} result={result} />}
        </>
      )}
    </LoadedContent>
  );
}

interface AnswerProps {
  attemptId: string;
  attempt: AttemptResult;
  result: QuestionResult;
  /** The same question in the assessment. A published one never loses a question. */
  question: AssessmentQuestion | undefined;
  languages: CatalogueLanguage[];
  onRejudged: () => void;
}

function Answer({ attemptId, attempt, result, question, languages, onRejudged }: AnswerProps) {
  const { position, title, kind, points, score, submissions } = result;
  // Between equal ones the newest is marked. Without points, none of them makes a difference.
  const counting = score > 0 ? submissions.find((submission) => submission.score === score)?.id : undefined;
  return (
    // Long lines of code scroll in their own box and do not make the page wider.
    <li className="min-w-0">
      <div className="flex flex-wrap items-baseline justify-between gap-x-8 border-b border-muted pb-2">
        <h2 className="text-lg font-semibold">
          {position}. {title}
        </h2>
        <p className="font-mono">
          {formatPoints(score)} / {points}
        </p>
      </div>
      {kind === 'MultipleChoice' ? (
        <Choice result={result} />
      ) : submissions.length === 0 ? (
        <p className="mt-3 text-muted">Nothing submitted.</p>
      ) : (
        <ul>
          {question &&
            submissions.map((submission) => (
              <CandidateSubmission
                key={submission.id}
                submission={submission}
                question={question}
                languageName={languages.find(({ id }) => id === submission.languageId)?.displayName ?? 'Another language'}
                isCounting={submission.id === counting}
                onRejudged={onRejudged}
              />
            ))}
        </ul>
      )}
      {kind !== 'MultipleChoice' && attempt.knowsOfWriting && (
        <HowWritten attemptId={attemptId} result={attempt} question={result} />
      )}
    </li>
  );
}

function Choice({ result: { chosenOption, isChoiceRight } }: { result: QuestionResult }) {
  return chosenOption === null ? (
    <p className="mt-3 text-muted">No answer.</p>
  ) : (
    <p className="mt-3 max-w-[70ch]">
      {chosenOption}{' '}
      <span className={`text-sm ${isChoiceRight ? 'text-accepted' : 'text-wrong'}`}>{isChoiceRight ? 'Right' : 'Wrong'}</span>
    </p>
  );
}
