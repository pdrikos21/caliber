/**
 * Measures Caliber on this computer: how fast it judges, how many people can work at the same time,
 * and what happens when one of its services dies. Requires Docker, Node.js and the built images.
 *
 *   node measure/measure.mjs                       everything
 *   node measure/measure.mjs judge --jobs 2,4,8    only the judge, with these numbers of jobs
 *   node measure/measure.mjs load --people 100     only the api, with this many candidates
 *   node measure/measure.mjs failures --only redis only one failure
 *
 * The report is written to measure/report.md.
 */
import { writeFileSync } from 'node:fs';
import { cpus, totalmem } from 'node:os';
import { parseArgs } from 'node:util';

import { measureFailures } from './failures.mjs';
import { measureJudge } from './judge.mjs';
import { measureLoad } from './load.mjs';
import { Stack, usual } from './stack.mjs';

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: {
    jobs: { type: 'string', default: '2,4,6' },
    people: { type: 'string', default: '50,150,300' },
    only: { type: 'string', default: '' },
  },
});
const parts = positionals.length > 0 ? positionals : ['judge', 'load', 'failures'];
const numbers = (text) => text.split(',').map(Number);
const started = Date.now();
const say = (text) => console.log(`${String(Math.round((Date.now() - started) / 1000)).padStart(5)} s  ${text}`);

const report = [
  '# Measured',
  '',
  `${new Date().toISOString().slice(0, 16).replace('T', ' ')} UTC, ${cpus()[0].model.trim()} with ${cpus().length} threads, ${Math.round(totalmem() / 1024 ** 3)} GB of memory, ${process.platform}.`,
  '',
];
const stack = new Stack();
let wasRunning = false;
let isCleaning = false;

async function clean() {
  if (isCleaning) {
    return;
  }
  isCleaning = true;
  say('removing the measured copy');
  await stack.down();
  if (wasRunning) {
    say('starting the usual Caliber again');
    await usual.start();
  }
}
// Ctrl+C must not leave the copy behind.
process.on('SIGINT', () => void clean().finally(() => process.exit(130)));

try {
  say('stopping the usual Caliber, which would take time and memory away');
  wasRunning = await usual.stop();
  say('starting a copy with its own empty data');
  await stack.up();
  if (parts.includes('judge')) {
    report.push(...(await measureJudge(stack, numbers(values.jobs), say)));
    await stack.setParallel(2);
  }
  if (parts.includes('load')) {
    report.push(...(await measureLoad(stack, numbers(values.people), say)));
  }
  if (parts.includes('failures')) {
    report.push(...(await measureFailures(stack, values.only ? values.only.split(',') : [], say)));
  }
} catch (error) {
  report.push('## Stopped by an error', '', '~~~', String(error.stack ?? error), '~~~', '');
  process.exitCode = 1;
} finally {
  await clean();
  report.push(`It took ${Math.round((Date.now() - started) / 60_000)} minutes.`);
  writeFileSync(new URL('report.md', import.meta.url), `${report.join('\n')}\n`);
  say('done: measure/report.md');
}
