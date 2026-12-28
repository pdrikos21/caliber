import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { useParams, useSearchParams } from 'react-router';

import type { AttemptResult, QuestionResult, Ranking, Review, SubmittedCode } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { Taken } from '../components/DecisionPart';
import { CheckField } from '../components/FormFields';
import { LoadedContent } from '../components/LoadedContent';
import { Everybody } from '../components/OpinionsPart';
import { PrintedCode } from '../components/PrintedCode';
import { ScoreBar } from '../components/ScoreBar';
import { SkillNote } from '../components/SkillResults';
import { VerdictMark } from '../components/VerdictMark';
import { Wordmark } from '../components/Wordmark';
import { ATTEMPT_STATUS } from '../domain/assessments';
import { count, formatMoment, formatPoints } from '../domain/format';
import { PARTS, partsOf, switched, withoutOf, type Part } from '../domain/report';
import { countingOf, hasStarted, timeTaken } from '../domain/results';
import { percentOf } from '../domain/skills';
import { outcomeOf } from '../domain/verdicts';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** Everything that a report can show. All of it is here before somebody can print. */
interface Content {
  result: AttemptResult;
  review: Review;
  ranking: Ranking;
  /** One entry per question. Null for multiple choice, and without a submission. */
  codes: (SubmittedCode | null)[];
}

/** The submission that a report shows. Without points, the newest one shows best how far somebody came. */
const shownOf = (question: QuestionResult) => countingOf(question) ?? question.submissions[0];

/** A report about one candidate, to print or to save as a PDF. The browser does both, so no other program is needed. */
export function ReportPage() {
  const { id = '', attemptId = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(async (): Promise<Content> => {
    const [result, review, ranking] = await Promise.all([
      api.send<AttemptResult>('GET', `results/${attemptId}`),
      api.send<Review>('GET', `results/${attemptId}/review`),
      api.send<Ranking>('GET', `assessments/${id}/results`),
    ]);
    const codes = await Promise.all(
      result.questions.map((question) => {
        const submission = shownOf(question);
        return submission ? api.send<SubmittedCode>('GET', `results/submissions/${submission.id}`) : null;
      }),
    );
    return { result, review, ranking, codes };
  }, [api, id, attemptId]);
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {(data) => <Prepared assessmentId={id} attemptId={attemptId} content={data} />}
    </LoadedContent>
  );
}

function Prepared({ assessmentId, attemptId, content }: { assessmentId: string; attemptId: string; content: Content }) {
  const [params, setParams] = useSearchParams();
  // The address follows a moment later, and a quick second click must not undo the first one.
  const [parts, setParts] = useState(() => partsOf(params));
  const change = (part: Part) => {
    const next = switched(parts, part);
    setParts(next);
    const without = withoutOf(next);
    setParams(without ? { without } : {}, { replace: true });
  };

  // The browser proposes the title as the name of the file.
  const { candidateName, assessmentTitle } = content.result;
  const title = `Report, ${parts.includes('name') ? `${candidateName}, ` : ''}${assessmentTitle}`;
  useEffect(() => {
    document.title = title;
  }, [title]);

  return (
    <>
      <section aria-label="What the report contains" className="print:hidden">
        <fieldset>
          <legend className="text-lg font-semibold">What the report contains</legend>
          <div className="mt-4 grid gap-x-10 gap-y-4 sm:grid-cols-2">
            {(Object.keys(PARTS) as Part[]).map((part) => (
              <div key={part}>
                <CheckField
                  label={PARTS[part].label}
                  aria-describedby={`about-${part}`}
                  checked={parts.includes(part)}
                  onChange={() => change(part)}
                />
                <p id={`about-${part}`} className="mt-0.5 text-sm text-muted">
                  {PARTS[part].hint}
                </p>
              </div>
            ))}
          </div>
        </fieldset>
        <p className="mt-6 max-w-[75ch] text-sm text-muted">
          Your private note is never part of it. Neither is what Caliber noted while the candidate worked, nor a similarity with
          others, because these are hints for you and prove nothing.
        </p>
        <div className="mt-6 mb-10 flex flex-wrap gap-3">
          <Button onClick={() => window.print()}>Print or save as PDF</Button>
          <ButtonLink look="quiet" to={`/assessments/${assessmentId}/results/${attemptId}`}>
            Back to the candidate
          </ButtonLink>
        </div>
      </section>
      <Paper content={content} attemptId={attemptId} parts={parts} />
    </>
  );
}

/** The report itself. It is light in both themes, so the screen shows what the printer gets. */
function Paper({ content: { result, review, ranking, codes }, attemptId, parts }: { content: Content; attemptId: string; parts: Part[] }) {
  const { state } = useSession();
  const [created] = useState(() => new Date().toISOString());
  const { candidateName, candidateEmail, assessmentTitle, status, score, totalPoints, startedAt, isFinal, skills, questions } = result;
  const has = (part: Part) => parts.includes(part);
  const isShown = hasStarted(status);
  const judges = [review.own, ...review.others].filter((card) => card && !card.isAbstention).length;
  return (
    <article
      aria-label="Report"
      data-theme="light"
      // Without "exact", a browser leaves out the bars, because they are only a background.
      className="mx-auto max-w-[52rem] border border-line bg-surface px-6 py-8 text-ink [print-color-adjust:exact] sm:px-12 sm:py-12 print:max-w-none print:border-0 print:p-0"
    >
      <div className="flex flex-wrap items-baseline justify-between gap-x-8 gap-y-1 border-b border-muted pb-3">
        <Wordmark />
        <p className="text-sm text-muted">
          Created on {formatMoment(created)}
          {state.status === 'signedIn' && ` by ${state.account.fullName}`}
        </p>
      </div>
      <h1 className="mt-8 text-3xl font-semibold tracking-tight">{has('name') ? candidateName : 'A candidate'}</h1>
      <p className="mt-1 text-muted">
        {has('name') && `${candidateEmail}, `}&ldquo;{assessmentTitle}&rdquo;
      </p>

      {isShown ? (
        <>
          <p className="mt-6 text-2xl font-semibold">
            <span className="font-mono">
              {formatPoints(score)} / {totalPoints}
            </span>{' '}
            <span className="text-base font-normal text-muted">points, {percentOf(score, totalPoints)}%</span>
          </p>
          {!isFinal && <p className="mt-1 text-limit">The points can still change.</p>}
          {startedAt && (
            <p className="mt-1">
              Started {formatMoment(startedAt)}
              {timeTaken(result) && `, used ${timeTaken(result)}`}.
            </p>
          )}
          {has('others') && <Compared attemptId={attemptId} ranking={ranking} />}
        </>
      ) : (
        <p className="mt-6">{ATTEMPT_STATUS[status]}. There are no answers.</p>
      )}

      {has('decision') && review.decisions.length > 0 && (
        <Chapter title="Decision">
          <ol className="grid gap-4">
            {review.decisions.map((decision, index) => (
              // The newest one stands first, and nothing changes here.
              <li key={index} className="break-inside-avoid">
                {index === 1 && <p className="mb-2 text-sm text-muted">Earlier decisions</p>}
                <Taken decision={decision} isNewest={index === 0} />
              </li>
            ))}
          </ol>
        </Chapter>
      )}

      {has('skills') && isShown && skills.length > 0 && (
        <Chapter title="Points per skill">
          <dl className="grid grid-cols-2 gap-x-10 gap-y-4">
            {skills.map(({ name, score: own, points }) => (
              <div key={name} className="break-inside-avoid">
                <dt>{name}</dt>
                <dd>
                  <ScoreBar score={own} points={points} />
                </dd>
              </div>
            ))}
          </dl>
          <SkillNote />
        </Chapter>
      )}

      {has('team') && judges > 0 && (
        <Chapter title="Opinions of the team">
          {review.showsOthers ? (
            <Everybody review={review} ownTitle={review.own?.recruiterName ?? ''} />
          ) : (
            <p>
              {count(judges, 'person has', 'people have')} given grades. They are not shown, because the author of this report has
              not handed in a scorecard.
            </p>
          )}
        </Chapter>
      )}

      {has('answers') && isShown && (
        <Chapter title="Answers">
          <ol className="grid gap-8">
            {questions.map((question, index) => (
              <Answer key={question.id} question={question} code={codes[index] ?? null} />
            ))}
          </ol>
        </Chapter>
      )}

      <p className="mt-10 border-t border-line pt-3 text-sm text-muted">
        The points come from automatic tests. {has('team') && judges > 0 && 'The grades are the opinion of people and never change the points. '}
        Caliber proposes no decision.
      </p>
    </article>
  );
}

function Compared({ attemptId, ranking }: { attemptId: string; ranking: Ranking }) {
  const betterThan = ranking.candidates.find((candidate) => candidate.attemptId === attemptId)?.betterThan ?? null;
  const others = ranking.candidates.filter(({ status, isFinal }) => status === 'Finished' && isFinal).length - 1;
  return (
    betterThan !== null && (
      <p className="mt-1">
        More points than {betterThan}% of the {count(others, 'other candidate')} so far.
      </p>
    )
  );
}

function Chapter({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section aria-label={title} className="mt-10">
      <h2 className="mb-4 border-b border-line pb-1 text-lg font-semibold">{title}</h2>
      {children}
    </section>
  );
}

function Answer({ question, code }: { question: QuestionResult; code: SubmittedCode | null }) {
  const { position, title, kind, points, score, chosenOption, isChoiceRight, submissions, leftOutTests } = question;
  const shown = shownOf(question);
  const outcome = shown ? outcomeOf(shown) : null;
  const counting = code?.tests.filter(({ isLeftOut }) => !isLeftOut) ?? [];
  return (
    // Code may continue on the next page. A short answer stays in one piece.
    <li className={code ? '' : 'break-inside-avoid'}>
      <h3 className="flex justify-between gap-x-6 font-semibold">
        <span>
          {position}. {title}
        </span>
        <span className="font-mono font-normal whitespace-nowrap">
          {formatPoints(score)} / {points}
        </span>
      </h3>
      {kind === 'MultipleChoice' ? (
        <p className="mt-1">
          {chosenOption ?? 'No answer.'}{' '}
          {chosenOption !== null && (
            <span className={`text-sm ${isChoiceRight ? 'text-accepted' : 'text-wrong'}`}>{isChoiceRight ? 'Right' : 'Wrong'}</span>
          )}
        </p>
      ) : code ? (
        <>
          <p className="mt-1 mb-2 flex break-after-avoid flex-wrap items-center gap-x-6 gap-y-1 text-sm">
            <span>{code.language}</span>
            {outcome ? <VerdictMark verdict={outcome} withName /> : <span>Waits for its verdict.</span>}
            {counting.length > 0 && (
              <span>
                {counting.filter(({ verdict }) => verdict === 'Accepted').length} of {count(counting.length, 'test')} passed
              </span>
            )}
            {leftOutTests > 0 && <span>{count(leftOutTests, 'test')} left out for everybody</span>}
            <span className="text-muted">
              {submissions.length === 1 ? 'The only submission' : `One of ${submissions.length} submissions`}
            </span>
          </p>
          <PrintedCode label={`Answer to question ${position}`} languageKey={code.languageKey} source={code.source} />
        </>
      ) : (
        <p className="mt-1 text-muted">Nothing submitted.</p>
      )}
    </li>
  );
}
