/** What the results of candidates say. */
import type { AttemptResult, AttemptStatus, QuestionResult, ScoredSubmission } from '../api/types';
import { formatSpan } from './format';

/** Nobody has points before the start, so a zero would say something wrong. */
export const hasStarted = (status: AttemptStatus): boolean => status === 'Running' || status === 'Finished';

/**
 * The submission whose points the candidate got. Between equal ones it is the newest. Without
 * points, none of them makes a difference.
 */
export const countingOf = ({ score, submissions }: QuestionResult): ScoredSubmission | undefined =>
  score > 0 ? submissions.find((submission) => submission.score === score) : undefined;

/** How long a finished attempt took, for example "22 min 5 s". Null while it runs. */
export const timeTaken = ({ status, startedAt, endsAt }: AttemptResult): string | null =>
  status === 'Finished' && startedAt && endsAt ? formatSpan(Date.parse(endsAt) - Date.parse(startedAt)) : null;
