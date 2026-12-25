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
  startedAt: string | null;
  deadline: string | null;
  finishedAt: string | null;
  /** The clock of the server when it answered. The clock of this computer can be wrong. */
  serverTime: string;
}

export type ProblemKind = 'Stdio' | 'Sql' | 'MultipleChoice';

/** What a solution may use, before the language adjustments. */
export interface Limits {
  wallTimeMs: number;
  memoryMb: number;
}

export interface Language {
  id: string;
  key: string;
  displayName: string;
  version: string;
  /** The time limit is multiplied by it. */
  timeMultiplier: number;
}

/** A question as a candidate gets it. Hidden tests are only counted. */
export interface Question {
  id: string;
  position: number;
  points: number;
  title: string;
  kind: ProblemKind;
  /** Markdown. */
  statement: string;
  /** Null for multiple choice. */
  limits: Limits | null;
  languages: Language[];
  visibleTests: { input: string; expected: string }[];
  hiddenTestCount: number;
  /** The four options in an order of the candidate's own. Empty for code and SQL. */
  options: { id: string; text: string }[];
}

/** Everything that a candidate has answered so far. */
export interface Answers {
  submissions: { id: string; questionId: string }[];
  choices: { questionId: string; optionId: string }[];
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
