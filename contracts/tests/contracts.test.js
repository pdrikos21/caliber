// Contract tests: valid messages pass, and every dangerous or inconsistent one is rejected.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import Ajv2020 from 'ajv/dist/2020.js';
import addFormats from 'ajv-formats';
import { languages, jobFor, result, report, similarity, similarityReport } from './samples.js';

const ajv = new Ajv2020({ allErrors: true, allowUnionTypes: true });
addFormats(ajv);

const load = (name) =>
  ajv.compile(JSON.parse(readFileSync(new URL(`../schemas/${name}.v1.schema.json`, import.meta.url), 'utf8')));

const validators = {
  job: load('execution-job'),
  result: load('execution-result'),
  report: load('execution-report'),
  similarity: load('similarity-request'),
  similarityReport: load('similarity-report'),
};

const accepts = (name, message) =>
  assert.ok(validators[name](message), JSON.stringify(validators[name].errors, null, 2));
const rejects = (name, message) => assert.equal(validators[name](message), false);

const [python] = languages;
const pythonJob = () => structuredClone(jobFor(python));
const sqlJob = () => structuredClone(jobFor(languages.find((l) => l.key === 'sql')));

for (const language of languages) {
  test(`job: accepts ${language.key}`, () => accepts('job', jobFor(language)));
}

test('job: rejects an image that Caliber did not build', () => {
  for (const image of ['python:3', 'evil/sandbox-python:v1', 'caliber/sandbox-python', 'caliber/sandbox-python:v1 --privileged']) {
    const job = pythonJob();
    job.language.image = image;
    rejects('job', job);
  }
});

test('job: rejects a source file name that leaves the work folder', () => {
  const job = pythonJob();
  job.language.sourceFileName = '../main.py';
  rejects('job', job);
});

test('job: rejects a command given as one shell string', () => {
  const job = pythonJob();
  job.language.runCommand = 'python3 /work/main.py';
  rejects('job', job);
});

test('job: the exit code for memory is optional, but never zero', () => {
  const job = structuredClone(jobFor(languages.find((l) => l.key === 'java')));
  // Zero means success, so it cannot mean anything else.
  for (const code of [0, 256, null, '3']) {
    job.language.memoryExitCode = code;
    rejects('job', job);
  }
  delete job.language.memoryExitCode;
  accepts('job', job);
});

test('job: rejects oversized source, no tests and unknown fields', () => {
  rejects('job', { ...pythonJob(), source: 'x'.repeat(65537) });
  rejects('job', { ...pythonJob(), testCases: [] });
  rejects('job', { ...pythonJob(), mounts: ['/:/host'] });
});

test('job: keeps stdio and sql test cases apart', () => {
  rejects('job', { ...pythonJob(), testCases: sqlJob().testCases });
  rejects('job', { ...sqlJob(), testCases: pythonJob().testCases });
  rejects('job', { ...pythonJob(), orderMatters: true });
  const { orderMatters, ...withoutOrder } = sqlJob();
  rejects('job', withoutOrder);
});

test('job: multiple choice never reaches the runner', () => {
  rejects('job', { ...pythonJob(), problemKind: 'multipleChoice' });
});

test('result: accepts judged, compile error and system error', () => {
  accepts('result', result());
  accepts('result', { ...result(), verdict: 'compileError', testResults: [] });
  accepts('result', { ...result(), outcome: 'systemError', verdict: null, errorCode: 'internalError', testResults: [] });
});

test('result: a runner of an older version does not measure everything', () => {
  const { judgingTimeMs, ...older } = result();
  accepts('result', older);
  accepts('result', { ...result(), testResults: [{ ...result().testResults[0], cpuTimeMs: null, peakMemoryKb: null }] });
  rejects('result', { ...result(), judgingTimeMs: -1 });
});

test('result: a missing MongoDB report does not invalidate the verdict', () => {
  accepts('result', { ...result(), reportRef: null });
});

test('result: a system error cannot carry a verdict, a judged run must', () => {
  rejects('result', { ...result(), outcome: 'systemError', errorCode: 'internalError' });
  rejects('result', { ...result(), verdict: null });
  rejects('result', { ...result(), testResults: [] });
});

test('result: rejects program output, so hidden tests cannot leak', () => {
  const message = result();
  message.testResults[0].stdout = 'secret';
  rejects('result', message);
});

test('report: accepts program output and compiler output', () => {
  accepts('report', report());
  accepts('report', { ...report(), compilerOutput: { text: 'error: ...', isCut: true }, tests: [] });
});

test('report: rejects what the api could not read or show', () => {
  rejects('report', { ...report(), _id: 7 });
  rejects('report', { ...report(), compilerOutput: 'error: ...' });
  // The runner does not know which tests are hidden, so it must not claim anything about it.
  const message = report();
  message.tests[0].isHidden = true;
  rejects('report', message);
});

test('similarity: needs at least two submissions, with their source', () => {
  accepts('similarity', similarity());
  rejects('similarity', { ...similarity(), submissions: similarity().submissions.slice(0, 1) });
  const message = similarity();
  delete message.submissions[0].source;
  rejects('similarity', message);
});

test('similarity: nobody has a name there', () => {
  // The service compares texts. Whose they are, only the api knows.
  const message = similarity();
  message.submissions[0].candidateName = 'Eleni';
  rejects('similarity', message);
  rejects('similarity', { ...similarity(), assessmentTitle: 'Backend' });
});

test('similarity report: percentages and lines have to make sense', () => {
  accepts('similarityReport', similarityReport());
  accepts('similarityReport', { ...similarityReport(), pairs: [], pairCount: 0 });
  for (const change of [{ percent: 101 }, { percentWithNames: -1 }, { firstLines: [[0, 1]] }, { secondLines: [[1, 2, 3]] }, { firstLines: [] }]) {
    const message = similarityReport();
    Object.assign(message.pairs[0], change);
    rejects('similarityReport', message);
  }
});
