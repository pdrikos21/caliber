/** More time for one candidate than for the others, as the recruiter sees it. */
import type { Assessment, CandidateInvitation, GivenTime } from '../api/types';
import { count } from './format';

/** Limits of the api, which checks them again. */
export const MAX_EXTRA_PERCENT = 200;
export const MAX_EXTRA_MINUTES = 480;

type Extra = Pick<GivenTime, 'percent' | 'minutes'>;

/** The time of one candidate for a whole assessment, by the same rule as in the api: every question is rounded up. */
export function minutesWith(
  { isTimedPerQuestion, durationMinutes, questions }: Pick<Assessment, 'isTimedPerQuestion' | 'durationMinutes' | 'questions'>,
  { percent, minutes }: Extra,
): number {
  const own = (usual: number) => usual + Math.ceil((usual * percent) / 100) + minutes;
  return isTimedPerQuestion
    ? questions.reduce((sum, question) => sum + own(question.minutes ?? 0), 0)
    : own(durationMinutes);
}

/** What somebody gave, for example "25% and 10 minutes more". */
export function describeExtra({ percent, minutes }: Extra, isTimedPerQuestion: boolean): string {
  const parts = [
    percent > 0 && `${percent}%`,
    minutes > 0 && `${count(minutes, 'minute')}${isTimedPerQuestion ? ' per question' : ''}`,
  ].filter(Boolean);
  return parts.length === 0 ? 'No extra time' : `${parts.join(' and ')} more`;
}

/** Extra time makes sense until the attempt is over, and only for somebody who can still start. */
export const canGetTime = ({ status, attemptStatus }: CandidateInvitation): boolean =>
  status === 'Open' || (status === 'Accepted' && attemptStatus !== 'Finished' && attemptStatus !== 'Missed');
