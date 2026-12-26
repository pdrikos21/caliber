// Valid sample messages, shared by every contract test.
const id = (n) => `00000000-0000-4000-8000-${String(n).padStart(12, '0')}`;
const now = '2026-12-24T09:00:00Z';

const python = {
  key: 'python', version: '3', image: 'caliber/sandbox-python:v1', sourceFileName: 'main.py',
  compile: null, runCommand: ['python3', '/work/main.py'],
  timeMultiplier: 3, memoryOverheadMb: 16, maxProcesses: 16,
};

// A native compiler builds once, then the binary runs for every test.
const native = (key, compiler, extension) => ({
  key, version: '14', image: 'caliber/sandbox-gcc:v1', sourceFileName: `main.${extension}`,
  compile: { command: [compiler, '-O2', '-o', '/build/main', `/work/main.${extension}`], timeMs: 10000, memoryMb: 512 },
  runCommand: ['/build/main'], timeMultiplier: 1, memoryOverheadMb: 0, maxProcesses: 16,
});

// The seven languages of the first release. The final commands arrive with the sandbox images.
export const languages = [
  python,
  native('c', 'gcc', 'c'),
  native('cpp', 'g++', 'cpp'),
  {
    key: 'java', version: '25', image: 'caliber/sandbox-java:v1', sourceFileName: 'Main.java',
    compile: { command: ['javac', '-d', '/build', '/work/Main.java'], timeMs: 20000, memoryMb: 512 },
    runCommand: ['java', '-XX:+ExitOnOutOfMemoryError', '-cp', '/build', 'Main'],
    timeMultiplier: 2, memoryOverheadMb: 96, maxProcesses: 64, memoryExitCode: 3,
  },
  {
    key: 'csharp', version: '14', image: 'caliber/sandbox-dotnet:v1', sourceFileName: 'Program.cs',
    compile: { command: ['dotnet', 'exec', '/caliber/compiler/csc.dll', '/work/Program.cs'], timeMs: 20000, memoryMb: 512 },
    runCommand: ['dotnet', 'exec', '--runtimeconfig', '/caliber/program.json', '/build/main.dll'],
    timeMultiplier: 2, memoryOverheadMb: 64, maxProcesses: 64, memoryExitCode: 5,
  },
  {
    key: 'javascript', version: '24', image: 'caliber/sandbox-node:v1', sourceFileName: 'main.js',
    compile: null, runCommand: ['node', '--max-old-space-size-percentage=100', '/work/main.js'],
    timeMultiplier: 2, memoryOverheadMb: 64, maxProcesses: 32,
  },
  {
    key: 'sql', version: '3.46', image: 'caliber/sandbox-sqlite:v1', sourceFileName: 'query.sql',
    compile: null, runCommand: ['python3', '-I', '/caliber/run_query.py', '/work/query.sql'],
    timeMultiplier: 2, memoryOverheadMb: 32, maxProcesses: 16, memoryExitCode: 5,
  },
];

export function jobFor(language) {
  const isSql = language.key === 'sql';
  return {
    schemaVersion: 1, eventId: id(1), correlationId: id(2), createdAt: now,
    submissionId: id(3), executionId: id(4), problemVersionId: id(5),
    problemKind: isSql ? 'sql' : 'stdio',
    language,
    source: isSql ? 'SELECT name FROM customers ORDER BY name' : 'solution source code',
    limits: { wallTimeMs: 1000, memoryMb: 128, maxOutputBytes: 65536, totalTimeMs: 60000 },
    ...(isSql ? { orderMatters: true } : {}),
    testCases: isSql
      ? [{ testCaseId: id(6), setupSql: "CREATE TABLE customers(name TEXT); INSERT INTO customers VALUES ('Ada');", expectedRows: [['Ada']] }]
      : [{ testCaseId: id(6), stdin: '1 2 3\n', expectedStdout: '6\n' }],
  };
}

export const result = () => ({
  schemaVersion: 1, eventId: id(10), correlationId: id(2), completedAt: now,
  submissionId: id(3), executionId: id(4), runnerId: 'runner-1',
  outcome: 'judged', verdict: 'accepted', errorCode: null, compileTimeMs: null,
  testResults: [{ testCaseId: id(6), verdict: 'accepted', wallTimeMs: 42, cpuTimeMs: 30, peakMemoryKb: 9200 }],
  reportRef: id(4),
});

const printed = (text) => ({ text, isCut: false });

export const report = () => ({
  _id: id(4), schemaVersion: 1, submissionId: id(3), runnerId: 'runner-1', createdAt: now, compilerOutput: null,
  tests: [{ testCaseId: id(6), verdict: 'wrongAnswer', exitCode: 0, stdout: printed('41'), stderr: printed('') }],
});

export const progress = () => ({
  schemaVersion: 1, eventId: id(20), correlationId: id(2), occurredAt: now,
  submissionId: id(3), executionId: id(4), sequence: 2,
  stage: 'testFinished', testCaseId: id(6), testVerdict: 'accepted',
});

export const similarity = () => ({
  schemaVersion: 1, analysisId: id(30), correlationId: id(2), createdAt: now,
  assessmentId: id(31), problemVersionId: id(5), languageKey: 'python',
  submissions: [
    { submissionId: id(3), source: 'print(sum(numbers))' },
    { submissionId: id(7), source: 'print(sum(values))' },
  ],
});
