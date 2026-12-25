/** Words for questions, and the form in which an author writes one. */
import type {
  AuthoredLimits,
  AuthoredOption,
  AuthoredQuestion,
  AuthoredTest,
  CatalogueLanguage,
  Difficulty,
  ProblemKind,
} from '../api/types';

export const KINDS: Record<ProblemKind, string> = {
  Stdio: 'Program',
  Sql: 'SQL',
  MultipleChoice: 'Multiple choice',
};

export const DIFFICULTIES: readonly Difficulty[] = ['Easy', 'Medium', 'Hard'];

/** Kinds that can be written in the browser, with their part of an address. SQL follows with its sandbox. */
export type WritableKind = 'code' | 'choice';

export const writableKindOf = (kind: ProblemKind): WritableKind | null =>
  kind === 'Stdio' ? 'code' : kind === 'MultipleChoice' ? 'choice' : null;

/** A test in the form. The number of a field is text while somebody types. */
export interface TestDraft extends Omit<AuthoredTest, 'weight'> {
  /** Tells the tests apart while they are added and removed. */
  key: number;
  weight: string;
}

export type LimitsDraft = Record<keyof AuthoredLimits, string>;

/** Everything in the form. The part of the other kind is there, but nobody sees or sends it. */
export interface QuestionDraft {
  title: string;
  difficulty: Difficulty;
  statement: string;
  languageIds: string[];
  limits: LimitsDraft;
  tests: TestDraft[];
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

/** An empty form. A new program question offers every language, because that suits most of them. */
export const emptyDraft = (languages: CatalogueLanguage[]): QuestionDraft => ({
  title: '',
  difficulty: 'Easy',
  statement: '',
  languageIds: languages.map(({ id }) => id),
  limits: limitsDraft(USUAL_LIMITS),
  // One example for the candidate, and one test that shows whether the program really works.
  tests: [newTest(1, false), newTest(2, true)],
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
    statement: question.statement,
    languageIds: empty.languageIds.filter((id) => question.languageIds.includes(id)),
    limits: question.limits ? limitsDraft(question.limits) : empty.limits,
    tests: question.tests.map((test, index) => ({ ...test, key: index + 1, weight: String(test.weight) })),
    options: question.options.length > 0 ? question.options.map(({ text }) => text) : empty.options,
    correctOption: Math.max(0, question.options.findIndex(({ isCorrect }) => isCorrect)),
    explanation: question.explanation ?? '',
  };
}

/** What the api takes as the content of a question. */
export function contentOf(draft: QuestionDraft, kind: WritableKind): object {
  const { statement, languageIds, limits, tests, options, correctOption, explanation } = draft;
  return kind === 'code'
    ? {
        statement,
        languageIds,
        limits: Object.fromEntries(Object.entries(limits).map(([name, value]) => [name, Number(value)])),
        tests: tests.map(
          ({ input, expected, isHidden, weight }): AuthoredTest => ({ input, expected, isHidden, weight: Number(weight) }),
        ),
      }
    : {
        statement,
        options: options.map((text, index): AuthoredOption => ({ text, isCorrect: index === correctOption })),
        explanation: explanation.trim() || null,
      };
}

/** True when both forms say the same, so there is nothing to save. */
export const isSame = (a: object, b: object): boolean => JSON.stringify(a) === JSON.stringify(b);
