/**
 * A backup that nobody ever restored is only a hope. This proves that ours come back, in a copy of
 * Caliber with its own data and other passwords. The usual one is saved once and never written to.
 *
 *   node backup/prove.mjs
 */
import { cp, open, rm } from 'node:fs/promises';
import { join } from 'node:path';
import { isDeepStrictEqual } from 'node:util';

import {
  PROGRAMS, each, judged, newAssessment, newCandidate, newRecruiter, record, signIn, submit, wait,
} from '../measure/people.mjs';
import { Stack, usual as usualStack } from '../measure/stack.mjs';
import { backup, check, count, describe, inspect, restore, seconds, usual } from './store.mjs';

const started = Date.now();
const say = (text) => console.log(`${seconds(started).padStart(5)} s  ${text}`);
let failures = 0;
function expect(what, isTrue, detail = '') {
  failures += isTrue ? 0 : 1;
  console.log(`${isTrue ? '   ok  ' : ' WRONG '} ${what}${isTrue || !detail ? '' : `: ${detail}`}`);
}

/** Everything that a company can read about these candidates, from both databases. */
async function read(recruiter, { assessment, people, submissions }) {
  const ask = async (path) => {
    const { status, data } = await recruiter.ask('GET', path);
    return { path, status, data };
  };
  return [
    await ask(`assessments/${assessment.id}/results`),
    ...(await each(submissions, 4, (id) => ask(`results/submissions/${id}`))),
    ...(await each(submissions, 4, (id) => ask(`results/submissions/${id}/report`))),
    ...(await each(people, 4, (person) => ask(`results/${person.attemptId}/events`))),
    ...(await each(people, 4, (person) => ask(`results/${person.attemptId}/questions/${person.program}/writing`))),
  ];
}

/** Three candidates who are done, and one whose program still waits when the backup is taken. */
async function work(stack) {
  const recruiter = await newRecruiter(stack);
  const assessment = await newAssessment(recruiter);
  const people = await each([1, 2, 3], 3, () => newCandidate(stack, recruiter, assessment));
  const programs = [PROGRAMS.right, PROGRAMS.wrong, PROGRAMS.right];
  const submissions = await each(people, 3, async (person, index) => {
    await record(person);
    return (await submit(person, programs[index])).data.id;
  });
  await judged(recruiter, submissions, 60_000);
  await each(people, 3, (person) => person.must('POST', `${person.path}/finish`));

  const late = await newCandidate(stack, recruiter, await newAssessment(recruiter));
  await stack.compose('stop', 'runner');
  const waiting = (await submit(late, PROGRAMS.right)).data.id;
  // Long enough to travel into Redis, which no backup contains.
  await wait(5000);
  people.concat(late).forEach((person) => person.leave());
  return { recruiter, assessment, people, submissions, waiting };
}

/** The checks with invented people, whose every answer is known. */
async function proveInvented(folders) {
  let stack = new Stack();
  say('a copy with invented people');
  await stack.up();
  const before = await work(stack);
  const then = await read(before.recruiter, before);
  const missing = then.filter(({ status, data }) => status !== 200 || data.isAvailable === false || (data.state ?? 'Available') !== 'Available');
  expect('the results, reports and recordings are there to begin with', missing.length === 0,
    missing.map(({ path, status }) => `${path} ${status}`).join(', '));

  const backupStarted = Date.now();
  const { folder, manifest } = await backup((...args) => stack.compose(...args));
  folders.push(folder);
  say(`backup in ${seconds(backupStarted)} s: ${describe(manifest)}`);
  const tooLate = await newRecruiter(stack);

  say('the copy is lost with all its data, and a new one with other passwords takes its place');
  await stack.down();
  stack = new Stack();
  await stack.up();
  expect('the new one knows nobody', (await signIn(stack, before.recruiter.email)).status === 401);

  const damaged = `${folder}-damaged`;
  folders.push(damaged);
  await cp(folder, damaged, { recursive: true });
  const file = await open(join(damaged, 'caliber.bak'), 'r+');
  await file.write(Buffer.from('damage'), 0, 6, 5000);
  await file.close();
  expect('a damaged backup is refused', await check(damaged).then(() => false, () => true));

  const restoreStarted = Date.now();
  await restore((...args) => stack.compose(...args), folder);
  say(`restored in ${seconds(restoreStarted)} s, until everything was healthy again`);

  const { person: recruiter, status } = await signIn(stack, before.recruiter.email);
  expect('the recruiter signs in with the old password', status === 200, `status ${status}`);
  const now = await read(recruiter, before);
  const different = then.filter((answer, index) => !isDeepStrictEqual(answer, now[index]));
  expect(`all ${then.length} answers about results, reports and recordings are the same`, different.length === 0,
    different.map(({ path }) => path).join(', '));
  const [waiting] = await judged(recruiter, [before.waiting], 180_000);
  expect('the program that waited is judged now', waiting.status === 'Completed' && waiting.verdict === 'Accepted', waiting.status);
  expect('whoever came after the backup is gone', (await signIn(stack, tooLate.email)).status === 401);
  await inspect((...args) => stack.compose(...args));
  expect('SQL Server finds no damage in its database', true);
  return stack;
}

/** The backup of the usual Caliber, restored into the same copy. Only numbers are looked at. */
async function proveOwn(stack, folder) {
  const compose = (...args) => stack.compose(...args);
  say('the backup of the usual Caliber, in the copy');
  const manifest = await restore(compose, folder);
  expect('the api started with it, so every migration fits', true);
  // At once, because after a minute the api begins to delete what is due.
  const { rows, documents } = await count(compose);
  const differences = Object.entries({ ...manifest.rows, ...manifest.documents })
    .filter(([name, amount]) => ({ ...rows, ...documents })[name] !== amount)
    .map(([name, amount]) => `${name} ${amount} -> ${({ ...rows, ...documents })[name]}`);
  expect(`every table and collection has as many entries as before: ${describe(manifest)}`, differences.length === 0, differences.join(', '));
  await inspect(compose);
  expect('SQL Server finds no damage in its database', true);
}

const invented = [];
let stack = null;
let wasRunning = false;
async function clean() {
  say('removing the copy');
  // Whatever goes wrong here, the usual Caliber has to come back.
  await new Stack().down().catch((error) => say(`the copy is still there: ${error.message}`));
  await Promise.all(invented.map((folder) => rm(folder, { recursive: true, force: true, maxRetries: 5 })));
  if (wasRunning) {
    say('starting the usual Caliber again');
    wasRunning = false;
    await usualStack.start();
  }
}
process.on('SIGINT', () => void clean().finally(() => process.exit(130)));

try {
  let own = null;
  if (await usualStack.isRunning()) {
    const ownStarted = Date.now();
    own = await backup(usual);
    say(`the usual Caliber is saved in ${seconds(ownStarted)} s: ${own.folder}`);
  }
  say('stopping the usual Caliber, which would take memory away');
  wasRunning = await usualStack.stop();
  stack = await proveInvented(invented);
  if (own) {
    await proveOwn(stack, own.folder);
  }
} catch (error) {
  failures++;
  console.log(` WRONG  stopped by an error: ${error.stack ?? error}`);
} finally {
  await clean();
  say(failures === 0 ? 'proven: the backups come back' : `${failures} things are wrong`);
  process.exitCode = failures === 0 ? 0 : 1;
}
