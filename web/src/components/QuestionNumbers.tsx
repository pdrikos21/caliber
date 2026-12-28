import { Link } from 'react-router';

import type { Ranking } from '../api/types';
import { count } from '../domain/format';
import { aboutTime } from '../domain/results';
import { percentOf } from '../domain/skills';

interface Props {
  assessmentId: string;
  questions: Ranking['questions'];
  /** Everybody who has finished and has all verdicts. The numbers are about them. */
  candidates: number;
}

/** The questions with how they went for everybody together. A percentage never stands without its number of people. */
export function QuestionNumbers({ assessmentId, questions, candidates }: Props) {
  return (
    <section aria-labelledby="questions">
      <h2 id="questions" className="mt-10 text-lg font-semibold">
        The questions
      </h2>
      <div className="mt-3 overflow-x-auto">
        <table className="w-full max-w-4xl text-left">
          <thead className="text-sm text-muted">
            <tr className="border-b border-muted">
              <th className="py-2 pr-6 font-normal">Question</th>
              <th className="py-2 pr-6 text-right font-normal">Points</th>
              {candidates > 0 && (
                <>
                  <th className="py-2 pr-6 text-right font-normal">Every point</th>
                  <th className="py-2 pr-6 text-right font-normal">No answer</th>
                  <th className="py-2 text-right font-normal">Time</th>
                </>
              )}
            </tr>
          </thead>
          <tbody>
            {questions.map(({ id, position, title, points, leftOutTests, answered, solved, seconds }) => (
              <tr key={id} className="border-b border-line">
                <th scope="row" className="py-2 pr-6 font-normal">
                  {position}. {title}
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
                </th>
                <td className="py-2 pr-6 text-right font-mono">{points}</td>
                {candidates > 0 && (
                  <>
                    <td className="py-2 pr-6 text-right whitespace-nowrap">
                      <span className="font-mono">{percentOf(solved, candidates)}%</span>{' '}
                      <span className="text-sm text-muted">
                        {solved} of {candidates}
                      </span>
                    </td>
                    <td className="py-2 pr-6 text-right font-mono">{candidates - answered}</td>
                    <td className="py-2 text-right whitespace-nowrap">{seconds !== null && aboutTime(seconds)}</td>
                  </>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {candidates > 0 && (
        <p className="mt-3 max-w-[75ch] text-sm text-muted">
          These numbers are about the {count(candidates, 'candidate')} who finished and got every verdict.{' '}
          {candidates < 5 && 'So few people say little about a question. '}
          The time is an estimate: Caliber counts from the last answer to another question, and shows the median of those who got
          every point.
        </p>
      )}
    </section>
  );
}
