/** How the api answers while many candidates work at the same time, at the pace of real pages. */
import { each, median, newAssessment, newCandidate, newRecruiter, percentile, record, wait } from './people.mjs';

const SECONDS = 60;
/** The page sends its recording every ten seconds, and looks at the clock once per minute. */
const ROUND_MS = 10_000;

/** Ten seconds of somebody who types: a recording, a choice now and then, and a look at the own answers. */
async function work(person, round, note) {
  note('record', await record(person, round * ROUND_MS));
  if (round % 2 === 0) {
    const option = person.choice.options[round % person.choice.options.length].id;
    note('choose', await person.ask('PUT', `${person.path}/choices/${person.choice.id}`, { optionId: option }));
  } else {
    note('read', await person.ask('GET', `${person.path}/answers`));
  }
  if (round % 6 === 3) {
    note('read', await person.ask('GET', person.path));
  }
}

export async function measureLoad(stack, levels, say) {
  const recruiter = await newRecruiter(stack);
  const lines = [];
  let memory = {};
  for (const amount of levels) {
    say(`${amount} candidates join`);
    const assessment = await newAssessment(recruiter);
    const people = await each(Array.from({ length: amount }), 8, () => newCandidate(stack, recruiter, assessment));
    say(`${amount} candidates work for ${SECONDS} seconds`);
    const answers = [];
    const note = (kind, { status, ms }) => answers.push({ kind, status, ms });
    const ranking = [];
    const started = Date.now();
    const recruiting = (async () => {
      while (Date.now() - started < SECONDS * 1000) {
        ranking.push(await recruiter.ask('GET', `assessments/${assessment.id}/results`));
        await wait(5000);
      }
    })();
    const working = people.map(async (person, index) => {
      // Not everybody pressed start in the same moment.
      await wait((index / amount) * ROUND_MS);
      for (let round = 0; round < SECONDS / 10; round++) {
        const begun = Date.now();
        await work(person, round, note);
        await wait(Math.max(0, ROUND_MS - (Date.now() - begun)));
      }
    });
    await wait((SECONDS * 1000) / 2);
    memory = await stack.memory();
    await Promise.all([recruiting, ...working]);
    people.forEach((person) => person.leave());

    const times = answers.map(({ ms }) => ms);
    const failed = answers.filter(({ status }) => status < 200 || status > 299);
    lines.push({
      amount,
      requests: answers.length,
      median: median(times),
      p95: percentile(times, 0.95),
      p99: percentile(times, 0.99),
      ranking: median(ranking.map(({ ms }) => ms)),
      failed: failed.length,
      reasons: [...new Set(failed.map(({ kind, status }) => `${kind} ${status}`))].join(', '),
    });
  }
  recruiter.leave();
  const ms = (value) => `${value.toFixed(0)} ms`;
  return [
    `## The api: candidates who work at the same time, for ${SECONDS} seconds each`,
    '',
    '| Candidates | Requests | Median | 95% below | 99% below | Ranking of all of them | Failed |',
    '| --- | --- | --- | --- | --- | --- | --- |',
    ...lines.map(
      (line) =>
        `| ${line.amount} | ${line.requests} | ${ms(line.median)} | ${ms(line.p95)} | ${ms(line.p99)} | ${ms(line.ranking)} | ${line.failed}${line.reasons && ` (${line.reasons})`} |`,
    ),
    '',
    `Memory with ${lines.at(-1).amount} candidates: ${Object.entries(memory).map(([name, mb]) => `${name} ${mb} MB`).join(', ')}.`,
    '',
  ];
}
