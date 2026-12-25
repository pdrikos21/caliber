/**
 * What the api sends, field by field as in its own classes. The dates travel as text.
 * Only the fields that a page really shows are listed here.
 */

export type Role = 'Candidate' | 'Recruiter' | 'Admin';

export interface Account {
  id: string;
  email: string;
  fullName: string;
  role: Role;
}

/** The answer to every way of signing in. The refresh token is not here but in a cookie. */
export interface Session {
  accessToken: string;
  account: Account;
}

export type AttemptStatus = 'Waiting' | 'Running' | 'Finished' | 'Missed';

/** An assessment as its candidate sees it. */
export interface Attempt {
  id: string;
  title: string;
  organizationName: string;
  status: AttemptStatus;
  canStart: boolean;
  durationMinutes: number;
  questionCount: number;
  totalPoints: number;
  startBefore: string;
  deadline: string | null;
}

export type AssessmentStatus = 'Draft' | 'Published' | 'Closed';

/** One row in the list of a recruiter. */
export interface AssessmentSummary {
  id: string;
  title: string;
  status: AssessmentStatus;
  durationMinutes: number;
  questionCount: number;
  totalPoints: number;
}

/** One page of a long list. */
export interface Page<T> {
  items: T[];
  total: number;
}
