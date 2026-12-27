/**
 * The verdict vocabulary of the whole interface.
 * The keys are the names of the ExecutionResult contract, plus "systemError" for
 * a run that failed because of Caliber itself, and "visiblePassed" for a candidate who
 * does not hear everything about the hidden tests.
 */
import type { ProblemKind, SubmissionDetails } from '../api/types';

export type Verdict =
  | 'accepted'
  | 'visiblePassed'
  | 'wrongAnswer'
  | 'timeLimitExceeded'
  | 'memoryLimitExceeded'
  | 'runtimeError'
  | 'compileError'
  | 'skipped'
  | 'systemError';

export interface VerdictInfo {
  /** Short code, readable without colour. */
  code: string;
  /** Full name, in sentence case. */
  name: string;
  /** Tailwind text class of the verdict colour. Written out in full, or Tailwind would not find it. */
  textClass: string;
  /** Tailwind background class of the same colour, for marks on a ruler. */
  markClass: string;
  /** What happened, in one sentence for a candidate. */
  meaning: string;
}

export const VERDICTS: Record<Verdict, VerdictInfo> = {
  accepted: {
    code: 'AC',
    name: 'Accepted',
    textClass: 'text-accepted',
    markClass: 'bg-accepted',
    meaning: 'The output matched on every test, within the limits.',
  },
  visiblePassed: {
    code: 'VP',
    name: 'Visible tests passed',
    textClass: 'text-system',
    markClass: 'bg-system',
    meaning:
      'Only for candidates: every visible test passed. Some hidden ones did not, or the company tells about them after the end.',
  },
  wrongAnswer: {
    code: 'WA',
    name: 'Wrong answer',
    textClass: 'text-wrong',
    markClass: 'bg-wrong',
    meaning: 'The program finished, but its output differs from the expected one.',
  },
  timeLimitExceeded: {
    code: 'TLE',
    name: 'Time limit exceeded',
    textClass: 'text-limit',
    markClass: 'bg-limit',
    meaning: 'The program was still running at the time limit and was stopped.',
  },
  memoryLimitExceeded: {
    code: 'MLE',
    name: 'Memory limit exceeded',
    textClass: 'text-limit',
    markClass: 'bg-limit',
    meaning: 'The program asked for more memory than allowed and was stopped.',
  },
  runtimeError: {
    code: 'RE',
    name: 'Runtime error',
    textClass: 'text-fault',
    markClass: 'bg-fault',
    meaning: 'The program crashed, or printed more than allowed.',
  },
  compileError: {
    code: 'CE',
    name: 'Compile error',
    textClass: 'text-fault',
    markClass: 'bg-fault',
    meaning: 'The compiler rejected the code, so no test ran.',
  },
  skipped: {
    code: 'SK',
    name: 'Skipped',
    textClass: 'text-system',
    markClass: 'bg-system',
    meaning: 'Only for a single test: the time for all tests together was over before its turn.',
  },
  systemError: {
    code: 'SE',
    name: 'System error',
    textClass: 'text-system',
    markClass: 'bg-system',
    meaning: 'Caliber failed, not the candidate. The submission can run again and nothing is deducted.',
  },
};

/** A query has rows and not an output, and no compiler reads it. The other sentences fit both. */
const QUERY_MEANINGS: Partial<Record<Verdict, string>> = {
  accepted: 'The rows matched on every test, within the limits.',
  wrongAnswer: 'The query ran, but its rows differ from the expected ones.',
  timeLimitExceeded: 'The query was still running at the time limit and was stopped.',
  memoryLimitExceeded: 'The query asked for more memory than allowed and was stopped.',
  runtimeError: 'The database refused the query, or it returned more than allowed.',
};

/** What happened, in the words that fit the kind of the question. */
export const meaningOf = (verdict: Verdict, kind: ProblemKind): string =>
  (kind === 'Sql' && QUERY_MEANINGS[verdict]) || VERDICTS[verdict].meaning;

/** The api writes "WrongAnswer", the contract and this app "wrongAnswer". */
export const verdictOf = (judged: string): Verdict => (judged.charAt(0).toLowerCase() + judged.slice(1)) as Verdict;

/** The verdict of a whole submission, or null while it is still being judged. */
export function outcomeOf({ status, verdict }: Pick<SubmissionDetails, 'status' | 'verdict'>): Verdict | null {
  if (status === 'Failed') {
    return 'systemError';
  }
  if (verdict) {
    return verdictOf(verdict);
  }
  // The api keeps the verdict back when it would say something about a hidden test.
  return status === 'Completed' ? 'visiblePassed' : null;
}

/** Display order: the good news first, then from the program's fault to ours. */
export const VERDICT_ORDER = Object.keys(VERDICTS) as Verdict[];
