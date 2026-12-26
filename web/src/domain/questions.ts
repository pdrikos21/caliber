/** Words for questions, and the form in which an author writes one. */
import type {
  AuthoredLimits,
  AuthoredOption,
  AuthoredQuestion,
  AuthoredTest,
  CatalogueLanguage,
  CodeSample,
  Difficulty,
  ProblemKind,
} from '../api/types';

export const KINDS: Record<ProblemKind, string> = {
  Stdio: 'Program',
  Sql: 'SQL',
  MultipleChoice: 'Multiple choice',
};

export const DIFFICULTIES: readonly Difficulty[] = ['Easy', 'Medium', 'Hard'];

/** The kinds as parts of an address, in the browser and in the api. */
const PATHS = { Stdio: 'code', Sql: 'sql', MultipleChoice: 'choice' } as const satisfies Record<ProblemKind, string>;

export type QuestionPath = (typeof PATHS)[ProblemKind];

export const pathOf = (kind: ProblemKind): QuestionPath => PATHS[kind];

/** The kind of an address, or undefined when somebody typed something else. */
export const kindOf = (path: string | undefined): ProblemKind | undefined =>
  (Object.keys(PATHS) as ProblemKind[]).find((kind) => PATHS[kind] === path);

/** A test in the form. The number of a field is text while somebody types. */
export interface TestDraft extends Omit<AuthoredTest, 'weight'> {
  /** Tells the tests apart while they are added and removed. */
  key: number;
  weight: string;
}

export type LimitsDraft = Record<keyof AuthoredLimits, string>;

/** Everything in the form. The parts of the other kinds are there, but nobody sees or sends them. */
export interface QuestionDraft {
  title: string;
  difficulty: Difficulty;
  skills: string[];
  statement: string;
  languageIds: string[];
  limits: LimitsDraft;
  orderMatters: boolean;
  tests: TestDraft[];
  /** By the id of the language. An empty text means none. */
  starterCode: Record<string, string>;
  /** An empty text means none. */
  solution: CodeSample;
  options: string[];
  correctOption: number;
  explanation: string;
}

/** The usual limits of the api. */
const USUAL_LIMITS: AuthoredLimits = { wallTimeMs: 1000, memoryMb: 128, maxOutputBytes: 65_536, totalTimeMs: 60_000 };

const limitsDraft = (limits: AuthoredLimits): LimitsDraft => ({
  wallTimeMs: String(limits.wallTimeMs),
  memoryMb: String(limits.memoryMb),
  maxOutputBytes: String(limits.maxOutputBytes),
  totalTimeMs: String(limits.totalTimeMs),
});

export const newTest = (key: number, isHidden: boolean): TestDraft => ({
  key,
  input: '',
  expected: '',
  isHidden,
  weight: '1',
});

/**
 * An empty form. A new program question offers every language, because that suits most of them.
 * @param languages The ones that can answer this kind of question.
 */
export const emptyDraft = (languages: CatalogueLanguage[]): QuestionDraft => ({
  title: '',
  difficulty: 'Easy',
  skills: [],
  statement: '',
  languageIds: languages.map(({ id }) => id),
  limits: limitsDraft(USUAL_LIMITS),
  orderMatters: false,
  // One example for the candidate, and one test that shows whether the program really works.
  tests: [newTest(1, false), newTest(2, true)],
  starterCode: {},
  solution: { languageId: '', source: '' },
  options: ['', '', '', ''],
  correctOption: 0,
  explanation: '',
});

/** The form of a question that exists. Languages that were disabled since then cannot be chosen again. */
export function draftOf(question: AuthoredQuestion, languages: CatalogueLanguage[]): QuestionDraft {
  const empty = emptyDraft(languages);
  return {
    title: question.title,
    difficulty: question.difficulty,
    skills: question.skills,
    statement: question.statement,
    languageIds: empty.languageIds.filter((id) => question.languageIds.includes(id)),
    limits: question.limits ? limitsDraft(question.limits) : empty.limits,
    orderMatters: question.orderMatters,
    tests: question.tests.map((test, index) => ({ ...test, key: index + 1, weight: String(test.weight) })),
    starterCode: Object.fromEntries(question.starterCode.map(({ languageId, source }) => [languageId, source])),
    solution: question.solution ?? empty.solution,
    options: question.options.length > 0 ? question.options.map(({ text }) => text) : empty.options,
    correctOption: Math.max(0, question.options.findIndex(({ isCorrect }) => isCorrect)),
    explanation: question.explanation ?? '',
  };
}

/** The language of the solution: the chosen one, or the first one when that is not offered any more. */
export const solutionLanguageOf = ({ languageIds, solution }: QuestionDraft): string | undefined =>
  languageIds.includes(solution.languageId) ? solution.languageId : languageIds[0];

/** What the api takes as the content of a question. */
export function contentOf(draft: QuestionDraft, kind: ProblemKind): object {
  const { statement, languageIds, limits, orderMatters, tests, starterCode, solution, options, correctOption, explanation } = draft;
  if (kind === 'MultipleChoice') {
    return {
      statement,
      options: options.map((text, index): AuthoredOption => ({ text, isCorrect: index === correctOption })),
      explanation: explanation.trim() || null,
    };
  }
  const solutionLanguageId = solutionLanguageOf(draft);
  return {
    statement,
    languageIds,
    limits: Object.fromEntries(Object.entries(limits).map(([name, value]) => [name, Number(value)])),
    tests: tests.map(
      ({ input, expected, isHidden, weight }): AuthoredTest => ({ input, expected, isHidden, weight: Number(weight) }),
    ),
    starterCode: languageIds.flatMap((languageId): CodeSample[] =>
      starterCode[languageId]?.trim() ? [{ languageId, source: starterCode[languageId] }] : [],
    ),
    solution: solution.source.trim() && solutionLanguageId ? { languageId: solutionLanguageId, source: solution.source } : null,
    // The api refuses fields that a kind does not have.
    ...(kind === 'Sql' && { orderMatters }),
  };
}

/** True when both forms say the same, so there is nothing to save. */
export const isSame = (a: object, b: object): boolean => JSON.stringify(a) === JSON.stringify(b);
