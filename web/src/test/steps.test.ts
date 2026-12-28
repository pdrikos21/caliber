import { expect, test } from 'vitest';

import type { MeasuredTest } from '../api/types';
import { stepsOf } from '../domain/steps';

const measured = (wallTimeMs: number, cpuTimeMs: number | null): MeasuredTest => ({
  position: 1,
  isHidden: false,
  verdict: cpuTimeMs === null ? 'TimeLimitExceeded' : 'Accepted',
  wallTimeMs,
  cpuTimeMs,
  peakMemoryKb: null,
  isLeftOut: false,
});

const CODE = {
  submittedAt: '2027-01-01T10:00:00Z',
  rejudgedAt: null,
  judgedAt: '2027-01-01T10:00:05Z',
  compileTimeMs: 1000,
  judgingTimeMs: 4000,
  tests: [measured(200, 150), measured(300, 250)],
};

test('the steps add up to the whole time', () => {
  expect(stepsOf(CODE)).toEqual([
    { name: 'Waiting for a runner', ms: 1000 },
    { name: 'Preparing 3 sandboxes', ms: 2500 },
    { name: 'Compiling', ms: 1000 },
    { name: 'Running 2 tests', ms: 500, note: '400 ms of work for the processor' },
  ]);
});

test('a compile error ran no test, and a skipped test had no sandbox', () => {
  expect(stepsOf({ ...CODE, tests: [] })!.map(({ name }) => name)).toEqual([
    'Waiting for a runner',
    'Preparing 1 sandbox',
    'Compiling',
  ]);
  const skipped: MeasuredTest = { ...measured(0, null), verdict: 'Skipped' };
  const steps = stepsOf({ ...CODE, compileTimeMs: null, tests: [measured(1000, null), skipped] })!;
  // Nobody measured the processor for the test that was stopped, so no sum is shown.
  expect(steps.at(-1)).toEqual({ name: 'Running 1 test', ms: 1000, note: undefined });
  expect(steps[1]).toEqual({
    name: 'Preparing 1 sandbox',
    ms: 3000,
    note: 'with a second try of the first test that ran out of time',
  });
});

test('after judging again, the way starts there and not when it was handed in', () => {
  expect(stepsOf({ ...CODE, rejudgedAt: '2027-01-01T10:00:01Z' })![0]).toEqual({ name: 'Waiting for a runner', ms: 0 });
});

test('without a verdict or a measurement there is nothing to show', () => {
  expect(stepsOf({ ...CODE, judgedAt: null })).toBeNull();
  expect(stepsOf({ ...CODE, judgingTimeMs: null })).toBeNull();
});
