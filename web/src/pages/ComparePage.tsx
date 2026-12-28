import { useCallback, useState, type ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';

import type { AttemptResult, Ranking, RankingEntry, ReviewList } from '../api/types';
import { BothSolutions } from '../components/BothSolutions';
import { ButtonLink } from '../components/Button';
import { Disclosure } from '../components/Disclosure';
import { SelectField } from '../components/FormFields';
import { LoadedContent } from '../components/LoadedContent';
import { PageHeading } from '../components/PageHeading';
import { ScoreBar } from '../components/ScoreBar';
import { SkillNote } from '../components/SkillResults';
import { formatPoints } from '../domain/format';
import { hasStarted, timeTaken } from '../domain/results';
import { OUTCOMES, teamOf } from '../domain/reviews';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';

/** Two candidates of the same assessment side by side. Who they are stands in the address. */
export function ComparePage() {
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
          <PageHeading title={`Two candidates of "${data.assessmentTitle}"`}>
            Both had the same questions, points and time.
          </PageHeading>
          <div className="mt-6">
            <ButtonLink look="quiet" to={`/assessments/${id}/results`}>
              Back to all candidates
            </ButtonLink>
          </div>
          <Chosen assessmentId={id} ranking={data} reviews={reviews} />
        </>
      )}
    </LoadedContent>
  );
}

interface ChosenProps {
  assessmentId: string;
  ranking: Ranking;
  reviews: ReviewList;
}

/** The two lists to choose from. At the start, the two best candidates are chosen. */
function Chosen({ assessmentId, ranking, reviews }: ChosenProps) {
  const [params, setParams] = useSearchParams();
  const candidates = ranking.candidates.filter(({ status }) => hasStarted(status));
  const find = (name: string, not?: RankingEntry) =>
    candidates.find(({ attemptId }) => attemptId === params.get(name) && attemptId !== not?.attemptId) ??
    candidates.find((candidate) => candidate !== not && candidate.attemptId !== params.get(name === 'first' ? 'second' : 'first'));
  const first = find('first');
  const second = find('second', first);
  if (!first || !second) {
    return <p className="mt-8">This needs two candidates who have started.</p>;
  }

  const choose = (firstId: string, secondId: string) => setParams({ first: firstId, second: secondId }, { replace: true });
  const options = candidates.map(({ attemptId, candidateName, candidateEmail, score }) => (
    <option key={attemptId} value={attemptId}>
      {candidateName}, {candidateEmail}, {formatPoints(score)} of {ranking.totalPoints}
    </option>
  ));
  return (
    <>
      <div className="mt-8 grid gap-6 sm:grid-cols-2">
        {/* Somebody who chooses the other person wants both to change places. */}
        <SelectField
          label="First candidate"
          value={first.attemptId}
          onChange={({ target: { value } }) => choose(value, value === second.attemptId ? first.attemptId : second.attemptId)}
        >
          {options}
        </SelectField>
        <SelectField
          label="Second candidate"
          value={second.attemptId}
          onChange={({ target: { value } }) => choose(value === first.attemptId ? second.attemptId : first.attemptId, value)}
        >
          {options}
        </SelectField>
      </div>
      <Both
        key={`${first.attemptId} ${second.attemptId}`}
        assessmentId={assessmentId}
        ranking={ranking}
        reviews={reviews}
        pair={[first, second]}
      />
    </>
  );
}

interface BothProps extends ChosenProps {
  pair: [RankingEntry, RankingEntry];
}

/** Loads the answers of both. */
function Both({ pair, ...rest }: BothProps) {
  const { api } = useSession();
  const [firstId, secondId] = [pair[0].attemptId, pair[1].attemptId];
  const load = useCallback(
    () =>
      Promise.all([
        api.send<AttemptResult>('GET', `results/${firstId}`),
        api.send<AttemptResult>('GET', `results/${secondId}`),
      ]),
    [api, firstId, secondId],
  );
  const [results, reload] = useLoad(load);
  return (
    <LoadedContent content={results} reload={reload}>
      {(both) => <Comparison {...rest} pair={pair} results={both} />}
    </LoadedContent>
  );
}

interface ComparisonProps extends BothProps {
  results: [AttemptResult, AttemptResult];
}

function Comparison({ assessmentId, ranking, reviews, pair, results }: ComparisonProps) {
  const { skills, questions, totalPoints } = ranking;
  const [openId, setOpenId] = useState<string | null>(null);
  const opinions = pair.map((entry) => reviews.candidates.find(({ attemptId }) => attemptId === entry.attemptId));
  const isOpenEnded = pair.some(({ isFinal }) => !isFinal);
  return (
    <>
      {isOpenEnded && <p className="mt-6 text-limit">The points of at least one of them can still change.</p>}
      {/* All columns fit on a phone as well. Side by side is the whole point of this page. */}
      <div className="mt-8">
        <table className="w-full table-fixed text-left">
          <thead>
            <tr className="border-b border-muted align-bottom">
              <th scope="col" className="w-1/3 py-3 pr-3 text-sm font-normal text-muted">
                Points
              </th>
              {pair.map(({ attemptId, candidateName, candidateEmail }) => (
                <th key={attemptId} scope="col" className="py-3 pr-3 sm:pr-6">
                  <Link
                    to={`/assessments/${assessmentId}/results/${attemptId}`}
                    className="underline underline-offset-4 hover:text-action"
                  >
                    {candidateName}
                  </Link>
                  <span className="block text-sm font-normal break-words text-muted">{candidateEmail}</span>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            <ScoreRow name="All points" points={totalPoints} scores={[pair[0].score, pair[1].score]} />
            <Row name="Better than">{pair.map(({ betterThan }) => (betterThan === null ? '' : `${betterThan}% of the others`))}</Row>
            <Row name="Used">{results.map((result) => timeTaken(result) ?? 'Not finished')}</Row>
            {opinions.some((review) => review && review.scorecardCount > 0) && (
              <Row name={`Team, of ${reviews.highestGrade}`}>
                {opinions.map(
                  (review) =>
                    review && (
                      <>
                        {review.average !== null && (
                          <span className="block font-mono font-semibold">{formatPoints(review.average)}</span>
                        )}{' '}
                        <span className="text-sm text-muted">{teamOf(review)}</span>
                      </>
                    ),
                )}
              </Row>
            )}
            {opinions.some((review) => review?.outcome) && (
              <Row name="Decision">{opinions.map((review) => (review?.outcome ? OUTCOMES[review.outcome] : 'None yet'))}</Row>
            )}
          </tbody>
          {skills.length > 0 && (
            <tbody>
              <GroupHead>Skills</GroupHead>
              {skills.map(({ name, points }, index) => (
                <ScoreRow key={name} name={name} points={points} scores={[pair[0].skillScores[index]!, pair[1].skillScores[index]!]} />
              ))}
            </tbody>
          )}
          <tbody>
            <GroupHead>Questions</GroupHead>
            {questions.map(({ id, position, title, points }, index) => (
              <ScoreRow
                key={id}
                name={`${position}. ${title}`}
                points={points}
                scores={[pair[0].questionScores[index]!, pair[1].questionScores[index]!]}
              />
            ))}
          </tbody>
        </table>
      </div>
      {skills.length > 0 && <SkillNote />}

      <h2 className="mt-12 text-lg font-semibold">The answers</h2>
      <p className="mt-1 text-sm text-muted">The submission that counts, or the newest one when none has points.</p>
      <ul className="mt-4 border-t border-muted">
        {questions.map(({ id, position, title }) => {
          const [first, second] = results.map((result) => result.questions.find((question) => question.id === id)!);
          return (
            <Disclosure
              key={id}
              id={`answers-${id}`}
              isOpen={openId === id}
              onToggle={() => setOpenId(openId === id ? null : id)}
              summary={
                <span>
                  {position}. {title}
                </span>
              }
            >
              <BothSolutions
                answers={[
                  { name: pair[0].candidateName, result: first! },
                  { name: pair[1].candidateName, result: second! },
                ]}
              />
            </Disclosure>
          );
        })}
      </ul>
    </>
  );
}

function GroupHead({ children }: { children: ReactNode }) {
  return (
    <tr className="border-b border-muted">
      <th scope="colgroup" colSpan={3} className="pt-8 pb-2 text-lg font-semibold">
        {children}
      </th>
    </tr>
  );
}

function Row({ name, children }: { name: string; children: ReactNode[] }) {
  return (
    <tr className="border-b border-line align-top">
      <th scope="row" className="py-3 pr-3 font-normal break-words sm:pr-6">
        {name}
      </th>
      {children.map((cell, index) => (
        // Always the first and the second candidate.
        <td key={index} className="py-3 pr-3 sm:pr-6">
          {cell}
        </td>
      ))}
    </tr>
  );
}

function ScoreRow({ name, points, scores }: { name: string; points: number; scores: [number, number] }) {
  const highest = Math.max(...scores);
  // Where nobody has points, nobody was better.
  const isBest = (score: number) => score === highest && score > 0;
  return (
    <Row name={name}>
      {scores.map((score, index) => (
        <ScoreBar key={index} score={score} points={points} isStrong={isBest(score)} />
      ))}
    </Row>
  );
}
