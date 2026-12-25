import { useCallback } from 'react';
import { Link, useParams } from 'react-router';

import type { AttemptStatus, Ranking, RankingEntry } from '../api/types';
import { Button, ButtonLink } from '../components/Button';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { StatusLabel } from '../components/StatusLabel';
import { ATTEMPT_STATUS } from '../domain/assessments';
import { count, formatPoints } from '../domain/format';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** All candidates of an assessment, the best one first. */
export function RankingPage() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const load = useCallback(() => api.send<Ranking>('GET', `assessments/${id}/results`), [api, id]);
  const [ranking, reload] = useLoad(load);
  return (
    <LoadedContent content={ranking} reload={reload}>
      {(data) => (
        <>
          <PageHeading title={`Results of "${data.assessmentTitle}"`}>
            {data.candidates.length > 0 &&
              (data.isFinal
                ? 'The order is final.'
                : 'The order can still change: somebody has not finished, or a program waits for its verdict.')}
          </PageHeading>
          <div className="mt-6 flex flex-wrap gap-3">
            <ButtonLink look="quiet" to={`/assessments/${id}`}>
              Back to the assessment
            </ButtonLink>
            <Button look="quiet" onClick={reload}>
              Refresh
            </Button>
          </div>
          {data.candidates.length === 0 ? (
            <p className="mt-8">Nobody has accepted an invitation yet.</p>
          ) : (
            <RankingTable assessmentId={id} ranking={data} />
          )}
        </>
      )}
    </LoadedContent>
  );
}

/** Nobody has points before the start, so a zero would say something wrong. */
const hasStarted = (status: AttemptStatus) => status === 'Running' || status === 'Finished';

function RankingTable({ assessmentId, ranking }: { assessmentId: string; ranking: Ranking }) {
  const { questions, candidates, totalPoints } = ranking;
  return (
    <>
      {/* A narrow screen scrolls the table and not the whole page. */}
      <div className="mt-8 overflow-x-auto">
        <table className="w-full text-left">
          <thead className="text-sm text-muted">
            <tr className="border-b border-muted">
              <th className="px-3 py-2 font-normal">Candidate</th>
              <th className="px-3 py-2 font-normal">Status</th>
              <th className="px-3 py-2 text-right font-normal">Better than</th>
              <th className="px-3 py-2 text-right font-normal">Points of {totalPoints}</th>
              {questions.map(({ id, position, title }) => (
                <th key={id} aria-label={`Question ${position}, ${title}`} className="px-3 py-2 text-right font-normal">
                  {position}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {candidates.map((candidate) => (
              <CandidateRow key={candidate.attemptId} assessmentId={assessmentId} candidate={candidate} />
            ))}
          </tbody>
        </table>
      </div>
      <p className="mt-4 max-w-[70ch] text-sm text-muted">
        &ldquo;Better than&rdquo; is the share of the other finished candidates who have fewer points.
      </p>
      <h2 className="mt-10 text-lg font-semibold">The questions</h2>
      <ol className="mt-3 grid gap-1">
        {questions.map(({ id, position, title, points }) => (
          <li key={id}>
            {position}. {title} <span className="text-muted">{count(points, 'point')}</span>
          </li>
        ))}
      </ol>
    </>
  );
}

function CandidateRow({ assessmentId, candidate }: { assessmentId: string; candidate: RankingEntry }) {
  const { attemptId, candidateName, candidateEmail, status, score, isFinal, betterThan, questionScores } = candidate;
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
      {questionScores.map((points, index) => (
        // The scores have no id. They follow the order of the questions, which never changes any more.
        <td key={index} className="px-3 py-3 text-right font-mono text-muted">
          {isShown && formatPoints(points)}
        </td>
      ))}
    </tr>
  );
}
