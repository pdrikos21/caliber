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

/** The question that is open right now, in an assessment with a time per question. */
export interface OpenQuestion {
  id: string;
  position: number;
  minutes: number;
  deadline: string;
}

/** An assessment as its candidate sees it. */
export interface Attempt {
  id: string;
  title: string;
  organizationName: string;
  status: AttemptStatus;
  canStart: boolean;
  /** True when the questions come one after the other, each with a time of its own. */
  isTimedPerQuestion: boolean;
  /** Time for all questions together. */
  durationMinutes: number;
  questionCount: number;
  totalPoints: number;
  startBefore: string;
  startedAt: string | null;
  deadline: string | null;
  finishedAt: string | null;
  /** Null when all questions are open, or none is. */
  openQuestion: OpenQuestion | null;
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

/** Where the judging is. Failed means that Caliber itself had a problem. */
export type SubmissionStatus = 'Queued' | 'Running' | 'Completed' | 'Failed';

/** What the judging found, in the words of the api. */
export type JudgedVerdict =
  | 'Accepted'
  | 'WrongAnswer'
  | 'TimeLimitExceeded'
  | 'MemoryLimitExceeded'
  | 'RuntimeError'
  | 'CompileError'
  | 'Skipped';

/** A submission in a list, without its text. */
export interface SubmissionSummary {
  id: string;
  questionId: string;
  languageId: string;
  status: SubmissionStatus;
  submittedAt: string;
  verdict: JudgedVerdict | null;
  passedTests: number;
  judgedTests: number;
}

/** A submission with its text and one result per test. The content of a test is never in here. */
export interface SubmissionDetails extends Omit<SubmissionSummary, 'passedTests' | 'judgedTests'> {
  source: string;
  tests: { position: number; isHidden: boolean; verdict: JudgedVerdict; wallTimeMs: number }[];
}

/** The beginning of what a program or a compiler printed. */
export interface Output {
  text: string;
  /** True when there was more. */
  isCut: boolean;
}

/** What a program printed. A candidate gets the visible tests only. */
export interface Report {
  /** False when it was not recorded. The verdict counts all the same. */
  isAvailable: boolean;
  compilerOutput: Output | null;
  tests: { position: number; exitCode: number | null; stdout: Output; stderr: Output }[];
}

/** Everything that a candidate has answered so far. */
export interface Answers {
  /** Newest first. */
  submissions: SubmissionSummary[];
  choices: { questionId: string; optionId: string }[];
}

export type AssessmentStatus = 'Draft' | 'Published' | 'Closed';

/** One row in the list of a recruiter. */
export interface AssessmentSummary {
  id: string;
  title: string;
  status: AssessmentStatus;
  /** True when every question has a time of its own. */
  isTimedPerQuestion: boolean;
  /** Time for all questions together. */
  durationMinutes: number;
  questionCount: number;
  totalPoints: number;
}

/** A question inside an assessment, as its recruiter sees it. */
export interface AssessmentQuestion {
  /** Its place in the assessment. Changing, moving and removing use this id. */
  id: string;
  /** The question itself. */
  problemId: string;
  position: number;
  points: number;
  /** Counts only with a time per question. */
  minutes: number | null;
  /** Languages that it is limited to here. Empty means no limit of its own. */
  languageIds: string[];
  title: string;
  kind: ProblemKind;
  difficulty: Difficulty;
  /** The version that candidates get. */
  version: number;
  newestVersion: number;
}

/** An assessment with its questions. */
export interface Assessment extends Omit<AssessmentSummary, 'questionCount'> {
  /** Languages that programs are limited to. Empty means every language of each question. */
  languageIds: string[];
  /** Goes back with a change of the settings and with publishing. */
  stamp: string;
  questions: AssessmentQuestion[];
}

export type InvitationStatus = 'Open' | 'Accepted' | 'Expired' | 'Revoked';

/** An invitation and how far its candidate is. */
export interface CandidateInvitation {
  id: string;
  email: string;
  status: InvitationStatus;
  expiresAt: string;
  /** Null while nobody accepted, like the dates below. */
  attemptStatus: AttemptStatus | null;
  deadline: string | null;
  finishedAt: string | null;
}

/** One page of a long list. */
export interface Page<T> {
  items: T[];
  total: number;
}

export type Difficulty = 'Easy' | 'Medium' | 'Hard';

/** One entry of the language catalogue, as authors choose it. */
export interface CatalogueLanguage {
  id: string;
  displayName: string;
  version: string;
  kind: ProblemKind;
  /** False when new questions may not use it. */
  isEnabled: boolean;
}

/** One row in the list of questions. */
export interface QuestionSummary {
  id: string;
  title: string;
  kind: ProblemKind;
  difficulty: Difficulty;
  /** True for the public library, which every company can use and only an Admin changes. */
  isPublic: boolean;
  version: number;
}

/** What a solution may use, with every field. */
export interface AuthoredLimits extends Limits {
  maxOutputBytes: number;
  totalTimeMs: number;
}

export interface AuthoredTest {
  input: string;
  expected: string;
  isHidden: boolean;
  /** Share of the points, relative to the other tests. */
  weight: number;
}

export interface AuthoredOption {
  text: string;
  isCorrect: boolean;
}

/** A question with everything, also the hidden tests and the right option. Only for authors. */
export interface AuthoredQuestion extends QuestionSummary {
  /** True when a published assessment uses this version. A change then becomes the next version. */
  isFrozen: boolean;
  /** Goes back with a change, so nobody overwrites the work of a colleague. */
  stamp: string;
  statement: string;
  /** Null for multiple choice. */
  limits: AuthoredLimits | null;
  languageIds: string[];
  tests: AuthoredTest[];
  options: AuthoredOption[];
  explanation: string | null;
}
