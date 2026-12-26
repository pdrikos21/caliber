/** The way of a submission from the candidate to the verdict, in steps with their times. */
import type { SubmittedCode } from '../api/types';
import { count, formatDuration } from './format';

/** One part of the way. Parts of the same kind are added up. */
export interface Step {
  name: string;
  ms: number;
  note?: string;
}

/**
 * Null while there is no verdict, and for a verdict from before Caliber measured this.
 *
 * The runner sends durations and no times of day, so it does not matter whether the clocks of two
 * machines agree. Whatever the api saw on top of them was waiting.
 */
export function stepsOf(code: Omit<SubmittedCode, 'languageKey' | 'language' | 'timeMultiplier' | 'source'>): Step[] | null {
  const { submittedAt, rejudgedAt, judgedAt, compileTimeMs, judgingTimeMs } = code;
  if (judgedAt === null || judgingTimeMs === null) {
    return null;
  }
  const ran = code.tests.filter(({ verdict }) => verdict !== 'Skipped');
  const sum = (values: (number | null)[]) => values.reduce<number>((total, value) => total + (value ?? 0), 0);
  const testsMs = sum(ran.map(({ wallTimeMs }) => wallTimeMs));
  const cpuMs = sum(ran.map(({ cpuTimeMs }) => cpuTimeMs));
  const sandboxes = ran.length + (compileTimeMs === null ? 0 : 1);
  const waitingMs = Date.parse(judgedAt) - Date.parse(rejudgedAt ?? submittedAt) - judgingTimeMs;
  const steps: Step[] = [
    { name: 'Waiting for a runner', ms: waitingMs },
    {
      name: `Preparing ${count(sandboxes, 'sandbox', 'sandboxes')}`,
      ms: judgingTimeMs - (compileTimeMs ?? 0) - testsMs,
      // The runner repeats it, because the first start after a restart of the machine is slow.
      note: ran.some(({ verdict }) => verdict === 'TimeLimitExceeded')
        ? 'with a second try of the first test that ran out of time'
        : undefined,
    },
  ];
  if (compileTimeMs !== null) {
    steps.push({ name: 'Compiling', ms: compileTimeMs });
  }
  if (ran.length > 0) {
    const isWhole = ran.every((test) => test.cpuTimeMs !== null);
    steps.push({
      name: `Running ${count(ran.length, 'test')}`,
      ms: testsMs,
      // Without the tests that were stopped, the sum would say too little.
      note: isWhole ? `${formatDuration(cpuMs)} of work for the processor` : undefined,
    });
  }
  // Every number is rounded on its own, so a difference can end just below zero.
  return steps.map((step) => ({ ...step, ms: Math.max(0, step.ms) }));
}
