/** Words and rules for assessments, as their recruiter sees them. */
import type {
  Assessment,
  AssessmentQuestion,
  AssessmentStatus,
  AttemptStatus,
  CandidateInvitation,
  CatalogueLanguage,
} from '../api/types';
import { count, formatMoment } from './format';

export const STATUS: Record<AssessmentStatus, string> = {
  Draft: 'Draft',
  Published: 'Open to candidates',
  Closed: 'Closed',
};

/** An attempt in the words of the recruiter. */
export const ATTEMPT_STATUS: Record<AttemptStatus, string> = {
  Waiting: 'Not started',
  Running: 'In progress',
  Finished: 'Finished',
  Missed: 'Missed',
};

/** Limits of the api, which checks them again. */
export const MIN_DURATION = 5;
export const MAX_MINUTES = 480;
export const MAX_POINTS = 1000;

/**
 * The api writes "every language" as an empty list, so a language that joins the catalogue later
 * counts as well. On the page, that is a tick in every box.
 */
export const tickedOf = (limit: string[], offered: CatalogueLanguage[]): string[] =>
  offered.map(({ id }) => id).filter((id) => limit.length === 0 || limit.includes(id));

export const limitOf = (ticked: string[], offered: CatalogueLanguage[]): string[] =>
  ticked.length === offered.length ? [] : ticked;

/** The languages that are left when a question has a limit of its own. Empty when it has none. */
export const allowedOf = (assessment: Assessment, { languageIds }: AssessmentQuestion): string[] =>
  languageIds.filter((id) => assessment.languageIds.length === 0 || assessment.languageIds.includes(id));

/** What the page already knows to be missing before the draft can be published. The api checks more. */
export function gapsOf(assessment: Assessment): string[] {
  const { questions, isTimedPerQuestion, durationMinutes } = assessment;
  if (questions.length === 0) {
    return ['Add at least one question.'];
  }
  const gaps = questions.flatMap((question) => {
    const { position, minutes, languageIds } = question;
    return [
      ...(isTimedPerQuestion && minutes === null ? [`Question ${position} needs a time of its own.`] : []),
      ...(languageIds.length > 0 && allowedOf(assessment, question).length === 0
        ? [`Question ${position} has no language left, because the assessment allows other ones.`]
        : []),
    ];
  });
  if (isTimedPerQuestion && durationMinutes > MAX_MINUTES) {
    gaps.push(`All questions together take ${durationMinutes} minutes. At most ${MAX_MINUTES} are possible.`);
  }
  return gaps;
}

/** How far a candidate is, in the words of the recruiter. */
export function progressOf(invitation: CandidateInvitation): { label: string; note: string } {
  const { status, expiresAt, attemptStatus, deadline, finishedAt } = invitation;
  switch (status) {
    case 'Open':
      return { label: 'Invited', note: `The link works until ${formatMoment(expiresAt)}.` };
    case 'Expired':
      return { label: 'Link expired', note: `It worked until ${formatMoment(expiresAt)}.` };
    case 'Revoked':
      return { label: 'Withdrawn', note: 'The link does not work any more.' };
    case 'Accepted':
      break;
  }
  switch (attemptStatus) {
    case 'Running':
      return { label: 'In progress', note: deadline ? `The time ends on ${formatMoment(deadline)}.` : '' };
    case 'Finished':
      return {
        label: 'Finished',
        note: finishedAt
          ? `Handed in on ${formatMoment(finishedAt)}.`
          : deadline
            ? `The time ended on ${formatMoment(deadline)}.`
            : '',
      };
    case 'Missed':
      return { label: 'Missed', note: 'The candidate accepted, but did not start in time.' };
    default:
      return { label: 'Accepted', note: 'The candidate has not started yet.' };
  }
}

/** The time of an assessment, for example "60 minutes for all questions". */
export const describeTime = ({
  isTimedPerQuestion,
  durationMinutes,
}: Pick<Assessment, 'isTimedPerQuestion' | 'durationMinutes'>): string =>
  isTimedPerQuestion
    ? `A time per question, ${count(durationMinutes, 'minute')} together`
    : `${count(durationMinutes, 'minute')} for all questions`;
