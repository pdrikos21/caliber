import { useCallback, useState } from 'react';
import { Link, useParams } from 'react-router';

import type { Ranking, RankingEntry, ReviewList, ReviewSummary } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { SelectField } from '../components/FormFields';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { SkillNote } from '../components/SkillResults';
import { StatusLabel } from '../components/StatusLabel';
import { ATTEMPT_STATUS } from '../domain/assessments';
import { count, formatDay, formatPoints } from '../domain/format';
import { hasStarted } from '../domain/results';
import { soonDeleted } from '../domain/retention';
import { OUTCOMES, teamOf } from '../domain/reviews';
import { percentOf } from '../domain/skills';
import { useLoad } from '../hooks/useLoad';
import { useSearch } from '../hooks/useSearch';
import { useSession } from '../session/session';

/** All candidates of an assessment, the best one first. */
export function RankingPage() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(
    () =>
      Promise.all([
        api.send<Ranking>('GET', `assessments/${id}/results`),
        api.send<ReviewList>('GET', `assessments/${id}/reviews`),
      ]),
    [api, id],
  );
  const [content, reload] = useLoad(load);
  return (
    <LoadedContent content={content} reload={reload}>
      {([data, reviews]) => (
        <>
          <PageHeading title={`Results of "${data.assessmentTitle}"`}>
            {data.candidates.length > 0 &&
              (data.isFinal
                ? 'The order is final.'
                : 'The order can still change: somebody has not finished, or an answer waits for its verdict.')}
          </PageHeading>
          <div className="mt-6 flex flex-wrap gap-3">
            <ButtonLink look="quiet" to={`/assessments/${id}`}>
              Back to the assessment
            </ButtonLink>
            {data.candidates.filter(({ status }) => hasStarted(status)).length > 1 && (
              <ButtonLink look="quiet" to={`/assessments/${id}/compare`}>
                Compare two candidates
              </ButtonLink>
            )}
            <Button look="quiet" onClick={reload}>
              Refresh
            </Button>
          </div>
          <SoonDeleted candidates={data.candidates} />
          {data.candidates.length === 0 ? (
            <p className="mt-8">Nobody has accepted an invitation yet.</p>
          ) : (
            <RankingTable assessmentId={id} ranking={data} reviews={reviews} />
          )}
        </>
      )}
    </LoadedContent>
  );
}

/** A word in time, because nobody can bring the data back afterwards. */
function SoonDeleted({ candidates }: { candidates: RankingEntry[] }) {
  const [now] = useState(() => Date.now());
  const soon = soonDeleted(candidates, now);
  return (
    soon && (
      <p className="mt-6 max-w-[70ch] text-limit">
        {soon.amount === 1 ? '1 candidate is deleted' : `${soon.amount} candidates are deleted within the next two weeks, the first one`} on{' '}
        {formatDay(soon.first)}. Save a report of whoever you still need.
      </p>
    )
  );
}

interface TableProps {
  assessmentId: string;
  ranking: Ranking;
  reviews: ReviewList;
}

function RankingTable({ assessmentId, ranking, reviews }: TableProps) {
  const { questions, skills, candidates, totalPoints } = ranking;
  const { params, change } = useSearch();
  const isBySkill = skills.length > 0 && params.get('by') === 'skills';
  const hasDecisions = reviews.candidates.some(({ outcome }) => outcome !== null);
  return (
    <>
      {skills.length > 0 && (
        <div className="mt-8 max-w-60">
          <SelectField label="Points per" value={isBySkill ? 'skills' : ''} onChange={(event) => change('by', event.target.value)}>
            <option value="">Question</option>
            <option value="skills">Skill</option>
          </SelectField>
        </div>
      )}
      {/* A narrow screen scrolls the table and not the whole page. */}
      <div className="mt-8 overflow-x-auto">
        <table className="w-full text-left">
          <thead className="text-sm text-muted">
            <tr className="border-b border-muted">
              <th className="px-3 py-2 font-normal">Candidate</th>
              <th className="px-3 py-2 font-normal">Status</th>
              <th className="px-3 py-2 text-right font-normal">Better than</th>
              <th className="px-3 py-2 text-right font-normal">Points of {totalPoints}</th>
              {reviews.hasCriteria && <th className="px-3 py-2 text-right font-normal">Team of {reviews.highestGrade}</th>}
              {hasDecisions && <th className="px-3 py-2 font-normal">Decision</th>}
              {isBySkill
                ? skills.map(({ name, points }) => (
                    <th key={name} className="px-3 py-2 text-right align-bottom font-normal">
                      {name} <span className="whitespace-nowrap">of {points}</span>
                    </th>
                  ))
                : questions.map(({ id, position, title }) => (
                    <th key={id} aria-label={`Question ${position}, ${title}`} className="px-3 py-2 text-right font-normal">
                      {position}
                    </th>
                  ))}
            </tr>
          </thead>
          <tbody>
            {candidates.map((candidate) => (
              <CandidateRow
                key={candidate.attemptId}
                assessmentId={assessmentId}
                candidate={candidate}
                review={reviews.candidates.find(({ attemptId }) => attemptId === candidate.attemptId)}
                hasTeam={reviews.hasCriteria}
                hasDecisions={hasDecisions}
                skills={isBySkill ? skills : null}
              />
            ))}
          </tbody>
        </table>
      </div>
      <p className="mt-4 max-w-[70ch] text-sm text-muted">
        &ldquo;Better than&rdquo; is the share of the other finished candidates who have fewer points.
        {reviews.hasCriteria && (
          <>
            {' '}
            &ldquo;Team&rdquo; is the average grade of your colleagues and you. It never changes the order, and you see it after
            you hand in your own scorecard.
          </>
        )}
      </p>
      {isBySkill && <SkillNote />}
      <h2 className="mt-10 text-lg font-semibold">The questions</h2>
      <ol className="mt-3 grid gap-1">
        {questions.map(({ id, position, title, points, leftOutTests }) => (
          <li key={id}>
            {position}. {title} <span className="text-muted">{count(points, 'point')}</span>
            {leftOutTests > 0 && (
              <>
                {', '}
                <Link
                  to={`/assessments/${assessmentId}/questions/${id}/tests`}
                  className="text-action underline underline-offset-4"
                >
                  {count(leftOutTests, 'test')} left out
                </Link>
              </>
            )}
          </li>
        ))}
      </ol>
    </>
  );
}

interface RowProps {
  assessmentId: string;
  candidate: RankingEntry;
  /** Missing when somebody joined between the two requests. */
  review: ReviewSummary | undefined;
  hasTeam: boolean;
  hasDecisions: boolean;
  /** The skills as columns, or null for the questions. */
  skills: Ranking['skills'] | null;
}

function CandidateRow({ assessmentId, candidate, review, hasTeam, hasDecisions, skills }: RowProps) {
  const { attemptId, candidateName, candidateEmail, status, score, isFinal, betterThan, questionScores, skillScores } = candidate;
  const isShown = hasStarted(status);
  return (
    <tr className="border-b border-line">
      <th scope="row" className="px-3 py-3 font-normal">
        <Link
          to={`/assessments/${assessmentId}/results/${attemptId}`}
          className="font-semibold underline underline-offset-4 hover:text-action"
        >
          {candidateName}
        </Link>
        <span className="block text-sm text-muted">{candidateEmail}</span>
      </th>
      <td className="px-3 py-3">
        <StatusLabel label={ATTEMPT_STATUS[status]} isActive={status === 'Running'} />
        {status === 'Finished' && !isFinal && <span className="block text-sm text-limit">Waits for a verdict</span>}
      </td>
      <td className="px-3 py-3 text-right font-mono font-semibold">{betterThan === null ? '' : `${betterThan}%`}</td>
      <td className="px-3 py-3 text-right font-mono">{isShown && formatPoints(score)}</td>
      {hasTeam && <td className="px-3 py-3 text-right">{review && <Team review={review} />}</td>}
      {hasDecisions && <td className="px-3 py-3 whitespace-nowrap">{review?.outcome && OUTCOMES[review.outcome]}</td>}
      {/* The scores have no id. They follow the order of the columns. */}
      {skills
        ? skillScores.map((points, index) => (
            <td key={index} className="px-3 py-3 text-right font-mono">
              {isShown && (
                <>
                  {percentOf(points, skills[index]!.points)}%{' '}
                  <span className="block text-sm text-muted">{formatPoints(points)}</span>
                </>
              )}
            </td>
          ))
        : questionScores.map((points, index) => (
            <td key={index} className="px-3 py-3 text-right font-mono text-muted">
              {isShown && formatPoints(points)}
            </td>
          ))}
    </tr>
  );
}

/** The average of the team, or how many opinions wait behind the own one. */
function Team({ review }: { review: ReviewSummary }) {
  return review.average === null ? (
    <span className="text-sm text-muted">{teamOf(review)}</span>
  ) : (
    <>
      <span className="font-mono font-semibold">{formatPoints(review.average)}</span>{' '}
      <span className="block text-sm text-muted">{teamOf(review)}</span>
    </>
  );
}
