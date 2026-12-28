/**
 * Ends one service after the other in the middle of the work. Afterwards every accepted submission
 * has to have its verdict and its points, exactly once.
 */
import { PROGRAMS, each, judged, newAssessment, newCandidate, newRecruiter, record, submit, wait } from './people.mjs';

const PEOPLE = 10;
const DOWN_MS = 10_000;
/** A runner that died gives its jobs back after a minute, and a lost job is sent again after one and a half. */
const PATIENCE_MS = 5 * 60_000;

const CASES = [
  { title: 'The runner', service: 'runner' },
  { title: 'Redis', service: 'redis' },
  { title: 'Redis, and its data is gone', service: 'redis', forgets: true },
  { title: 'MongoDB', service: 'mongodb' },
  { title: 'MongoDB hangs', service: 'mongodb', hangs: true },
  { title: 'The api', service: 'api' },
  { title: 'SQL Server', service: 'sqlserver' },
];

const tally = (values) => {
  const counts = new Map();
  values.forEach((value) => counts.set(value, (counts.get(value) ?? 0) + 1));
  return [...counts].map(([value, amount]) => `${amount} x ${value}`).join(', ');
};

async function measureCase(stack, recruiter, { service, forgets, hangs }) {
  const assessment = await newAssessment(recruiter);
  const people = await each(Array.from({ length: PEOPLE }), 4, () => newCandidate(stack, recruiter, assessment));
  const accepted = [];
  const keep = (name) => ({ status, data }) => {
    if (status === 201 || status === 202) {
      accepted.push({ id: data.id, name });
    }
    return status;
  };
  // Two each, so there is work in every place: judged, being judged, in Redis, and in the database.
  for (const name of ['right', 'wrong']) {
    await each(people, PEOPLE, (person) => submit(person, PROGRAMS[name]).then(keep(name)));
  }
  await judged(recruiter, [accepted[0].id], 60_000);
  await (hangs ? stack.freeze(service) : stack.kill(service));
  // People do not stop because something is broken.
  const times = [];
  const timed = (answer) => {
    times.push(answer.ms);
    return answer;
  };
  const meanwhile = await each(people, PEOPLE, (person) => submit(person, PROGRAMS.right).then(timed).then(keep('right')));
  const submitting = tally(meanwhile);
  const statusOf = (answer) => timed(answer).status;
  const reading = await each(people, PEOPLE, (person) => person.ask('GET', `${person.path}/answers`).then(statusOf));
  const recording = await each(people, PEOPLE, (person) => record(person).then(statusOf));
  await wait(DOWN_MS);
  await (hangs ? stack.thaw(service) : stack.start(service));
  if (forgets) {
    await stack.forgetQueue();
  }
  const back = Date.now();
  // Whoever got an error tries again, as the page proposes.
  await each(people, PEOPLE, async (person, index) => {
    for (let round = 0; meanwhile[index] > 202 || meanwhile[index] === 0; round++) {
      meanwhile[index] = keep('right')(await submit(person, PROGRAMS.right));
      if (round === 60) {
        throw new Error(`the api still answers ${meanwhile[index]} after ${service} is back`);
      }
      await wait(1000);
    }
  });

  const results = await judged(recruiter, accepted.map(({ id }) => id), PATIENCE_MS);
  const recovered = Math.max(...results.map(({ judgedAt }) => new Date(judgedAt ?? NaN))) - back;
  const reports = await each(results, 8, async ({ id }) => (await recruiter.ask('GET', `results/submissions/${id}/report`)).data);
  const own = await each(people, 4, (person) => recruiter.must('GET', `results/${person.attemptId}`));
  const stored = own.flatMap(({ questions }) => questions[0].submissions);
  people.forEach((person) => person.leave());
  return {
    accepted: accepted.length,
    submitting,
    reading: tally(reading),
    recording: tally(recording),
    slowest: Math.max(...times) / 1000,
    missing: results.filter(({ status }) => status !== 'Completed').length,
    wrong: results.filter(({ status, verdict }, index) => status === 'Completed' && verdict !== PROGRAMS[accepted[index].name].verdict).length,
    points: own.filter(({ questions }) => questions[0].score !== 10).length,
    // The answer got lost on the way back, so the person tried again. One more submission harms nobody.
    unanswered: stored.length - accepted.length,
    noReport: reports.filter((report) => !report?.isAvailable).length,
    recovered: recovered / 1000,
    leftovers: await stack.leftovers(),
  };
}

export async function measureFailures(stack, only, say) {
  const lines = [];
  for (const failure of CASES.filter(({ service }) => only.length === 0 || only.includes(service))) {
    say(`failure: ${failure.title}`);
    const recruiter = await newRecruiter(stack);
    lines.push({ ...failure, ...(await measureCase(stack, recruiter, failure)) });
    recruiter.leave();
    say(JSON.stringify(lines.at(-1)));
  }
  return [
    `## Failures: a service ends without warning and is away for ${DOWN_MS / 1000} seconds and more`,
    '',
    `${PEOPLE} candidates hand in three programs each. The third one falls into the failure.`,
    '',
    '| What ended | Accepted | Without a verdict | Wrong verdict | Wrong points | Last verdict after the return | Without a report | Handing in meanwhile | Reading | Recording | Slowest answer |',
    '| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |',
    ...lines.map(
      (line) =>
        `| ${line.title} | ${line.accepted}${line.unanswered ? ` + ${line.unanswered} whose answer got lost` : ''} | ${line.missing} | ${line.wrong} | ${line.points} | ${line.recovered.toFixed(0)} s | ${line.noReport} | ${line.submitting} | ${line.reading} | ${line.recording} | ${line.slowest.toFixed(1)} s |`,
    ),
    '',
    `Sandboxes that are still there at the end: ${lines.at(-1).leftovers}. The runner removes those of a dead one when they are old enough to be sure.`,
    '',
    '"Handing in", "Reading" and "Recording" are answers of the web address during the failure: 200, 201 and 204 are a success, 503 says that something is away, and 0 is no answer at all.',
    '',
  ];
}
