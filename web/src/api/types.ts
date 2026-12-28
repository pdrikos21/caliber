/**
 * What the api sends, field by field as in its own classes. The dates travel as text.
 * Only the fields that a page really shows are listed here.
 */
import type { Origin, PastedText, Splice } from '../activity/chunk';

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
  /** How much of it only this candidate has. */
  extraMinutes: number;
  questionCount: number;
  totalPoints: number;
  startBefore: string;
  startedAt: string | null;
  deadline: string | null;
  finishedAt: string | null;
  /** Null when all questions are open, or none is. */
  openQuestion: OpenQuestion | null;
  /** True when solutions are compared with those of others. The page has to say it before the start. */
  comparesSolutions: boolean;
  /** The same for leaving the page and pasting. */
  recordsEvents: boolean;
  /** The same for every change in the editor. */
  recordsWriting: boolean;
  /** True when the editor and the judge can be tried now, before the start. */
  offersPractice: boolean;
  hiddenFeedback: HiddenFeedback;
  /** So many days after the end, everything about this attempt is deleted. Null when nobody promises it. */
  deletesAfterDays: number | null;
  /** When that happens. Null before the end, and when everything stays. */
  deletesAt: string | null;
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
  /** What the editor holds at the start, or null for an empty one. */
  starterCode: string | null;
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
  /** SQL only: whether the order of the rows is part of the answer. */
  orderMatters: boolean;
  languages: Language[];
  /** For SQL, the input creates the tables, and the expected rows are JSON. */
  visibleTests: { position: number; input: string; expected: string }[];
  hiddenTestCount: number;
  /** Tests that the company has left out, because they were wrong. The other two are without them. */
  leftOutTests: number;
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
  /** Null until it is completed. Completed and still null: the visible tests passed, and the hidden ones say something else or nothing yet. */
  verdict: JudgedVerdict | null;
  /** As far as the candidate may hear it. */
  passedTests: number;
  judgedTests: number;
  hiddenTests: HiddenTests | null;
}

/** What a candidate hears about hidden tests. */
export type HiddenFeedback = 'EachTest' | 'OnlyTheNumber' | 'AfterTheEnd';

/** The hidden tests as one number. Without it, each of them is shown, or none has run. */
export interface HiddenTests {
  /** Null while it is not told yet. */
  passed: number | null;
  total: number;
}

/** One test of a judged program. A program that was stopped at a limit has neither the time of the processor nor memory. */
export interface MeasuredTest {
  position: number;
  isHidden: boolean;
  verdict: JudgedVerdict;
  wallTimeMs: number | null;
  cpuTimeMs: number | null;
  peakMemoryKb: number | null;
  /** True when the company has left it out, so it counts for nobody. Never true for a candidate. */
  isLeftOut: boolean;
}

/**
 * A submission with its text and one result per test. The content of a test is never in here, and
 * candidates do not get the time and the memory of a hidden one either.
 */
export interface SubmissionDetails extends Omit<SubmissionSummary, 'passedTests' | 'judgedTests'> {
  source: string;
  tests: MeasuredTest[];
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
  /** All questions in their order. */
  questionIds: string[];
}

/** What a candidate can try before the clock starts. It has the same form as the real thing. */
export interface PracticeRoom {
  questions: Question[];
  /** Newest first. */
  submissions: SubmissionSummary[];
}

/** How a candidate did compared to the others. Both are null when there is nothing to tell. */
export interface Comparison {
  /** How many percent of the others have fewer points. */
  betterThan: number | null;
  others: number | null;
}

/** One candidate in the ranking. */
export interface RankingEntry {
  attemptId: string;
  candidateName: string;
  candidateEmail: string;
  status: AttemptStatus;
  startedAt: string | null;
  score: number;
  isFinal: boolean;
  /** How many percent of the other finished candidates have fewer points, or null. */
  betterThan: number | null;
  /** When everything about this candidate is deleted, or null for never. */
  deletesAt: string | null;
  /** In the order of the questions. */
  questionScores: number[];
  /** In the order of the skills. */
  skillScores: number[];
}

/** All candidates of an assessment, the best one first. */
export interface Ranking {
  assessmentTitle: string;
  totalPoints: number;
  /** False while one of the candidates can still change the order. */
  isFinal: boolean;
  /** Everybody who has finished and has all verdicts. The numbers of the questions are about them. */
  countedCandidates: number;
  questions: {
    id: string;
    position: number;
    title: string;
    points: number;
    /** Tests that count for nobody, because the company has left them out. */
    leftOutTests: number;
    /** Of the counted candidates: who handed in an answer, and who got every point. */
    answered: number;
    solved: number;
    /** Median time of those who solved it, as an estimate. Null when nobody did. */
    seconds: number | null;
  }[];
  /** What the questions ask for. Empty when nobody named any. */
  skills: { name: string; points: number }[];
  candidates: RankingEntry[];
}

/** A submission in the results, without its text. */
export interface ScoredSubmission {
  id: string;
  languageId: string;
  submittedAt: string;
  status: SubmissionStatus;
  verdict: JudgedVerdict | null;
  /** Null while there is no verdict. */
  score: number | null;
  /** Why Caliber could not judge it, or null. */
  failureCode: string | null;
}

/** The points of one question, and what they come from. */
export interface QuestionResult {
  id: string;
  position: number;
  title: string;
  kind: ProblemKind;
  points: number;
  score: number;
  /** Multiple choice only. Both are null without an answer. */
  isChoiceRight: boolean | null;
  chosenOption: string | null;
  skills: string[];
  /** Tests that count for nobody, because the company has left them out. */
  leftOutTests: number;
  /** Newest first. The best one counts. */
  submissions: ScoredSubmission[];
}

/** The points of all questions that ask for one skill. */
export interface SkillResult {
  name: string;
  points: number;
  score: number;
}

/** The points of one candidate, question by question. */
export interface AttemptResult
  extends Pick<RankingEntry, 'candidateName' | 'candidateEmail' | 'status' | 'score' | 'isFinal' | 'deletesAt'> {
  assessmentTitle: string;
  totalPoints: number;
  startedAt: string | null;
  /** When the candidate handed in, or else when the time is over. */
  endsAt: string | null;
  /** How much of the own time a finished candidate used, in percent. It does not tell who had extra time. */
  timeUsed: number | null;
  /** Whether the candidate was told that leaving the page and pasting are noted. Otherwise there is nothing. */
  knowsOfEvents: boolean;
  /** The same for every change in the editor. */
  knowsOfWriting: boolean;
  /** A question with two skills counts for both. */
  skills: SkillResult[];
  questions: QuestionResult[];
}

/**
 * How complete a recording is. Cut means that there was more than is kept of one attempt, and
 * HeldBack that the person who reads has to judge the candidate first.
 */
export type RecordingState = 'NotRecorded' | 'Unavailable' | 'Available' | 'Cut' | 'HeldBack';

/** What happened besides writing. All times are milliseconds since the start of the attempt. */
export interface RecordedEvents {
  state: RecordingState;
  away: AwayTime[];
  pastes: (PastedText & { at: number })[];
}

/** A time in which the page was not in front. */
export interface AwayTime {
  from: number;
  to: number;
}

/** The writing between opening an editor and leaving it. */
export interface WrittenPiece {
  languageKey: string;
  language: string;
  at: number;
  /** What was in the editor at first. */
  text: string;
  edits: WrittenEdit[];
  /** True when a part never arrived, so the piece ends too early. */
  isBroken: boolean;
}

export interface WrittenEdit extends Splice {
  at: number;
  /** Null when it was typed. */
  paste: Origin | null;
}

export interface RecordedWriting {
  state: RecordingState;
  pieces: WrittenPiece[];
}

/** The program of a candidate, for the recruiter who reads it. */
export interface SubmittedCode {
  languageKey: string;
  /** Name and version, for example "Python (3.14)". */
  language: string;
  timeMultiplier: number;
  source: string;
  submittedAt: string;
  /** When it was sent to the judge again. */
  rejudgedAt: string | null;
  judgedAt: string | null;
  compileTimeMs: number | null;
  /** The whole work of the runner. */
  judgingTimeMs: number | null;
  tests: MeasuredTest[];
}

/** One of two similar solutions. */
export interface SimilarSolution {
  attemptId: string;
  candidateName: string;
  candidateEmail: string;
  submissionId: string;
  /** What the other one has too. The first line is 1, and both ends belong to it. */
  lines: LineRange[];
}

export interface LineRange {
  from: number;
  to: number;
}

/** Two similar solutions of the same question in the same language. */
export interface SimilarPair {
  questionPosition: number;
  questionTitle: string;
  language: string;
  /** How much of the shorter solution is in the other one, whatever its names are. */
  percent: number;
  /** The same with the names as they were written. */
  percentWithNames: number;
  first: SimilarSolution;
  second: SimilarSolution;
}

/** Similar solutions of an assessment, the most similar ones first. */
export interface Similarity {
  assessmentTitle: string;
  /** The percentage that a pair had to reach. */
  from: number;
  /** Finished candidates with something to compare. */
  compared: number;
  /** Finished candidates who did not know about it before they started. */
  notTold: number;
  /** Finished candidates whom the person who reads has to judge first. */
  notJudged: number;
  /** Solutions beyond the 200 that are compared for each question and language. */
  leftOut: number;
  /** Solutions with too little code to say anything about them. */
  tooShort: number;
  /** All pairs, also those that are not in the list. */
  pairCount: number;
  pairs: SimilarPair[];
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
  /** What it asks for here. Candidates never see it. */
  skills: string[];
  title: string;
  kind: ProblemKind;
  difficulty: Difficulty;
  /** The version that candidates get. */
  version: number;
  newestVersion: number;
  /** Tests that count for nobody, because the company has left them out. */
  leftOutTests: number;
}

/** A test of a question in an assessment. Its content is in the version of the question. */
export interface QuestionTest {
  id: string;
  position: number;
  isHidden: boolean;
  weight: number;
  isLeftOut: boolean;
  /** Submissions that passed it, of those that it was used for. */
  passed: number;
  judged: number;
}

/** What another choice of tests does to the points of the whole assessment. */
export interface TestEffect {
  /** Goes back with a change, so nobody decides with old numbers. */
  stamp: string;
  changes: {
    attemptId: string;
    candidateName: string;
    before: number;
    after: number;
    /** The decision about the candidate. It never changes by itself. */
    outcome: DecisionOutcome | null;
  }[];
  /** How many others have started and keep their points. */
  unchanged: number;
}

/** The tests of a question in an assessment, and what was decided about them. */
export interface QuestionTests {
  assessmentTitle: string;
  problemId: string;
  position: number;
  title: string;
  points: number;
  tests: QuestionTest[];
  /** The newest one first. */
  history: { position: number; isLeftOut: boolean; reason: string; changedBy: string; changedAt: string }[];
  /** What all left out tests together did: the points with every test, and the points now. */
  effect: TestEffect;
}

/** An assessment with its questions. */
export interface Assessment extends Omit<AssessmentSummary, 'questionCount'> {
  /** Languages that programs are limited to. Empty means every language of each question. */
  languageIds: string[];
  /** Goes back with a change of the settings and with publishing. */
  stamp: string;
  /** From this percentage on, candidates hear how many others did worse. Null means never. */
  comparisonFrom: number | null;
  /** From this percentage on, two solutions are shown as similar. Null means that nobody compares them. */
  similarityFrom: number | null;
  /** Whether leaving the page and pasting are noted, without the pasted text. */
  recordsEvents: boolean;
  /** Whether every change in the editor is recorded, with the pasted text. */
  recordsWriting: boolean;
  /** Whether candidates can practise before the clock starts. */
  hasPractice: boolean;
  hiddenFeedback: HiddenFeedback;
  /** Whether interviewers see recordings and similar solutions only after their own scorecard. */
  hintsAfterJudging: boolean;
  /** So many days after the end of an attempt, everything about its candidate is deleted. Null means never. */
  deletesAfterDays: number | null;
  /** Before this moment, the setting deletes nothing. */
  deletesFrom: string | null;
  /** The best grade that interviewers can give. The lowest one is always 1. */
  highestGrade: number;
  /** What interviewers judge. Empty means that nobody gives grades. */
  criteria: Criterion[];
  /** True from the first scorecard on. */
  areCriteriaFixed: boolean;
  questions: AssessmentQuestion[];
}

/** Something that people judge and no test can measure. */
export interface Criterion {
  id: string;
  name: string;
  /** How much it counts next to the others. */
  weight: number;
  /** What to look for. */
  hint: string | null;
}

export type DecisionOutcome = 'Accepted' | 'OnHold' | 'Rejected';

/** What one recruiter thinks of a candidate. While it is hidden, only the name and the times are there. */
export interface Scorecard {
  recruiterName: string;
  /** True when this person only reads. */
  isAbstention: boolean;
  handedInAt: string;
  /** Set when it was changed after the person knew the others. */
  changedAt: string | null;
  average: number | null;
  comment: string | null;
  /** In the order of the criteria. Null for a criterion without a grade. */
  grades: (number | null)[] | null;
}

export interface Decision {
  outcome: DecisionOutcome;
  reason: string;
  decidedBy: string;
  decidedAt: string;
}

/** What this recruiter may know about the opinions on a candidate. */
export interface Review {
  highestGrade: number;
  criteria: Criterion[];
  /** Goes back with a scorecard, so no grade lands on another criterion. */
  stamp: string;
  /** False until this person hands in, or gives up judging. */
  showsOthers: boolean;
  own: Scorecard | null;
  others: Scorecard[];
  /** Null while the others are hidden. */
  team: {
    /** How many people gave grades. */
    count: number;
    average: number | null;
    criteria: { count: number; average: number | null; lowest: number | null; highest: number | null }[];
  } | null;
  /** The newest one first. It counts. */
  decisions: Decision[];
  /** The own private note. */
  note: string | null;
}

/** The line of one candidate in a list. */
export interface ReviewSummary {
  attemptId: string;
  scorecardCount: number;
  /** Whether this person has handed in, or only reads. */
  hasOwn: boolean;
  /** Null without grades, and while it is hidden. */
  average: number | null;
  outcome: DecisionOutcome | null;
}

/** All candidates of an assessment, as the team sees them. */
export interface ReviewList {
  highestGrade: number;
  hasCriteria: boolean;
  candidates: ReviewSummary[];
}

export type InvitationStatus = 'Open' | 'Accepted' | 'Expired' | 'Revoked';

/** An invitation and how far its candidate is. */
export interface CandidateInvitation {
  id: string;
  email: string;
  status: InvitationStatus;
  expiresAt: string;
  /** Null while nobody accepted, like everything below. */
  attemptId: string | null;
  attemptStatus: AttemptStatus | null;
  deadline: string | null;
  finishedAt: string | null;
  /** The time of this candidate for all questions, with the extra time. */
  minutes: number;
  /** So much more of the usual time than the others. */
  extraPercent: number;
  /** So many minutes more. With a time per question, every question gets them. */
  extraMinutes: number;
  /** Who changed the extra time, the newest change first. */
  timeHistory: GivenTime[];
}

/** One change of the extra time. The reason is not stored. */
export interface GivenTime {
  percent: number;
  minutes: number;
  givenBy: string;
  givenAt: string;
}

/** An invitation for a recruiter. The list only holds the ones that still work. */
export interface ColleagueInvitation {
  id: string;
  email: string;
  expiresAt: string;
}

/** A company that uses Caliber. Only an Admin sees this. */
export interface Company {
  id: string;
  name: string;
  /** False while it is suspended. */
  isActive: boolean;
}

/** One page of a long list. */
export interface Page<T> {
  items: T[];
  total: number;
}

export type Difficulty = 'Easy' | 'Medium' | 'Hard';

/** One entry of the language catalogue, as authors choose it. */
export interface CatalogueLanguage extends Omit<Language, 'starterCode'> {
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
  /** What it asks for, in the words of the author. */
  skills: string[];
}

/** What a solution may use, with every field. */
export interface AuthoredLimits extends Limits {
  maxOutputBytes: number;
  totalTimeMs: number;
}

export interface AuthoredTest {
  /** For SQL, the script that creates the tables. */
  input: string;
  /** For SQL, a JSON array of rows. */
  expected: string;
  isHidden: boolean;
  /** Share of the points, relative to the other tests. */
  weight: number;
}

export interface AuthoredOption {
  text: string;
  isCorrect: boolean;
}

/** Code that belongs to a question, in one of its languages. */
export interface CodeSample {
  languageId: string;
  source: string;
}

/** How the reference solution did on the tests of its question. */
export type SolutionCheck = Pick<SubmissionDetails, 'status' | 'verdict' | 'tests'>;

/** A question with everything, also the hidden tests, the solution and the right option. Only for authors. */
export interface AuthoredQuestion extends QuestionSummary {
  /** True when a published assessment uses this version. A change then becomes the next version. */
  isFrozen: boolean;
  /** Goes back with a change, so nobody overwrites the work of a colleague. */
  stamp: string;
  statement: string;
  /** Null for multiple choice. */
  limits: AuthoredLimits | null;
  /** SQL only: whether the order of the rows is part of the answer. */
  orderMatters: boolean;
  languageIds: string[];
  tests: AuthoredTest[];
  /** At most one per language. */
  starterCode: CodeSample[];
  /** The reference solution, or null. */
  solution: CodeSample | null;
  options: AuthoredOption[];
  explanation: string | null;
}
