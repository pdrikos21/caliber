import { useCallback, useRef, useState } from 'react';
import { Link, useParams } from 'react-router';

import type { Assessment, AssessmentQuestion, AttemptResult, CatalogueLanguage, QuestionResult } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { CandidateSubmission } from '../components/CandidateSubmission';
import { DeleteCandidate } from '../components/DeleteCandidate';
import { HowWritten } from '../components/HowWritten';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { PeopleSection } from '../components/PeopleSection';
import { SkillResults } from '../components/SkillResults';
import { SkillTags } from '../components/SkillTags';
import { StatusLabel } from '../components/StatusLabel';
import { WhileWorking } from '../components/WhileWorking';
import { ATTEMPT_STATUS } from '../domain/assessments';
import { count, formatMoment, formatPoints } from '../domain/format';
import { countingOf, hasStarted, timeTaken } from '../domain/results';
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
  const people = useRef<HTMLDivElement>(null);
  /** The own scorecard opens the hints. A new key loads them again, and everything else on the page stays. */
  const [judged, setJudged] = useState(0);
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
          {result.startedAt && (
            <p className="mt-2 text-muted">
              Started {formatMoment(result.startedAt)}
              {timeTaken(result) && `, used ${timeTaken(result)}`}.
            </p>
          )}
          <div className="mt-6 flex flex-wrap gap-3">
            <ButtonLink look="quiet" to={`/assessments/${id}/results`}>
              Back to all candidates
            </ButtonLink>
            {hasStarted(result.status) && (
              <ButtonLink look="quiet" to={`/assessments/${id}/compare?first=${attemptId}`}>
                Compare with another candidate
              </ButtonLink>
            )}
            <ButtonLink look="quiet" to={`/assessments/${id}/results/${attemptId}/report`}>
              Report to print
            </ButtonLink>
            {/* It stands below all answers, because it comes after reading them. */}
            <Button look="quiet" onClick={() => people.current?.focus()}>
              Opinions and decision
            </Button>
            <Button look="quiet" onClick={reload}>
              Refresh
            </Button>
          </div>
          {result.skills.length > 0 && hasStarted(result.status) && <SkillResults skills={result.skills} />}
          <ol className="mt-10 grid gap-10">
            {result.questions.map((question) => (
              <Answer
                key={question.id}
                judged={judged}
                assessmentId={id}
                attemptId={attemptId}
                attempt={result}
                result={question}
                question={assessment.questions.find(({ id: known }) => known === question.id)}
                languages={languages}
                onRejudged={reload}
              />
            ))}
          </ol>
          {result.knowsOfEvents && <WhileWorking key={judged} attemptId={attemptId} result={result} />}
          <div ref={people} tabIndex={-1} className="mt-14 scroll-mt-6 outline-none">
            <PeopleSection
              assessmentId={id}
              attemptId={attemptId}
              status={result.status}
              hidesHints={
                assessment.hintsAfterJudging &&
                (result.knowsOfEvents || result.knowsOfWriting || assessment.similarityFrom !== null)
              }
              onJudged={() => setJudged((last) => last + 1)}
            />
          </div>
          <DeleteCandidate assessmentId={id} attemptId={attemptId} result={result} onReload={reload} />
        </>
      )}
    </LoadedContent>
  );
}

interface AnswerProps {
  /** Changes when the hints open. */
  judged: number;
  assessmentId: string;
  attemptId: string;
  attempt: AttemptResult;
  result: QuestionResult;
  /** The same question in the assessment. A published one never loses a question. */
  question: AssessmentQuestion | undefined;
  languages: CatalogueLanguage[];
  onRejudged: () => void;
}

function Answer({ judged, assessmentId, attemptId, attempt, result, question, languages, onRejudged }: AnswerProps) {
  const { position, title, kind, points, score, skills, leftOutTests, submissions } = result;
  const counting = countingOf(result)?.id;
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
      {skills.length > 0 && (
        <div className="mt-3">
          <SkillTags skills={skills} />
        </div>
      )}
      {leftOutTests > 0 && question && (
        <p className="my-3 text-sm">
          <Link
            to={`/assessments/${assessmentId}/questions/${question.id}/tests`}
            className="text-action underline underline-offset-4"
          >
            {count(leftOutTests, 'test')} left out for everybody
          </Link>
        </p>
      )}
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
        <HowWritten key={judged} attemptId={attemptId} result={attempt} question={result} />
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
