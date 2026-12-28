/** How many submissions per second the runner judges, with several numbers of jobs at the same time. */
import { PROGRAMS, each, judged, median, newAssessment, newCandidate, newRecruiter, percentile, submit } from './people.mjs';

const PEOPLE = 12;
/** A candidate may have five waiting. The last of them is the slow one. */
const EACH = ['right', 'wrong', 'right', 'right', 'slow'];
const seconds = (from, to) => (new Date(to) - new Date(from)) / 1000;

export async function measureJudge(stack, levels, say) {
  const recruiter = await newRecruiter(stack);
  const assessment = await newAssessment(recruiter);
  const people = await each(Array.from({ length: PEOPLE }), 4, () => newCandidate(stack, recruiter, assessment));
  const lines = [];
  for (const parallel of levels) {
    say(`the judge with ${parallel} jobs at the same time`);
    await stack.setParallel(parallel);
    // The first start of an image is slower than all others, and it happens once a day.
    await judged(recruiter, [(await submit(people[0], PROGRAMS.slow)).data.id], 120_000);

    const sent = [];
    for (const name of EACH) {
      const answers = await each(people, PEOPLE, (person) => submit(person, PROGRAMS[name]));
      sent.push(...answers.map(({ data }) => ({ id: data.id, name })));
    }
    const results = await judged(recruiter, sent.map(({ id }) => id), 600_000);
    const first = Math.min(...results.map(({ submittedAt }) => new Date(submittedAt)));
    const last = Math.max(...results.map(({ judgedAt }) => new Date(judgedAt)));
    const slowTests = results.flatMap((result, index) =>
      sent[index].name === 'slow' ? result.tests.map(({ wallTimeMs }) => wallTimeMs) : [],
    );
    const quick = results.filter((_, index) => sent[index].name !== 'slow');
    lines.push({
      parallel,
      perSecond: results.length / seconds(first, last),
      job: median(quick.map(({ judgingTimeMs }) => judgingTimeMs)) / 1000,
      running: median(quick.map(({ tests }) => tests.reduce((sum, { wallTimeMs }) => sum + wallTimeMs, 0))) / 1000,
      wait: median(results.map(({ submittedAt, judgedAt }) => seconds(submittedAt, judgedAt))),
      longest: percentile(results.map(({ submittedAt, judgedAt }) => seconds(submittedAt, judgedAt)), 1),
      slowTest: median(slowTests),
      slowest: percentile(slowTests, 1),
      wrong: results.filter(({ verdict }, index) => verdict !== PROGRAMS[sent[index].name].verdict).length,
    });
  }
  people.forEach((person) => person.leave());
  recruiter.leave();
  return [
    `## The judge: ${PEOPLE * EACH.length} submissions at once, each with 3 tests in Python`,
    '',
    '| Jobs at once | Per second | One job | of it in the program | Median wait | Longest wait | Test that calculates, median | slowest | Wrong verdicts |',
    '| --- | --- | --- | --- | --- | --- | --- | --- | --- |',
    ...lines.map(
      (line) =>
        `| ${line.parallel} | ${line.perSecond.toFixed(2)} | ${line.job.toFixed(2)} s | ${line.running.toFixed(2)} s | ${line.wait.toFixed(0)} s | ${line.longest.toFixed(0)} s | ${line.slowTest} ms | ${line.slowest} ms | ${line.wrong} |`,
    ),
    '',
  ];
}
