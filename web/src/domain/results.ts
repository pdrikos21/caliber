/** What the results of candidates say. */
import type { AttemptResult, AttemptStatus, QuestionResult, ScoredSubmission } from '../api/types';

/** Nobody has points before the start, so a zero would say something wrong. */
export const hasStarted = (status: AttemptStatus): boolean => status === 'Running' || status === 'Finished';

/**
 * The submission whose points the candidate got. Between equal ones it is the newest. Without
 * points, none of them makes a difference.
 */
export const countingOf = ({ score, submissions }: QuestionResult): ScoredSubmission | undefined =>
  score > 0 ? submissions.find((submission) => submission.score === score) : undefined;

/**
 * How much of the time a finished attempt took, for example "71% of the time". Null while it runs.
 * It is a share and not a number of minutes, because that would tell who had extra time.
 */
export const timeTaken = ({ timeUsed }: AttemptResult): string | null => (timeUsed === null ? null : `${timeUsed}% of the time`);

/** An estimated time without false precision, for example "about 6 min". */
export const aboutTime = (seconds: number): string => (seconds < 60 ? 'under 1 min' : `about ${Math.round(seconds / 60)} min`);
