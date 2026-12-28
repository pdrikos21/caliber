/**
 * Saves the data of Caliber into a new folder in backups/, while people go on working.
 *
 *   node backup/backup.mjs             one more backup
 *   node backup/backup.mjs --keep 14   the same, and then only the newest 14 stay
 */
import { parseArgs } from 'node:util';

import { backup, describe, keepOnly, seconds, usual } from './store.mjs';

const { values } = parseArgs({ options: { keep: { type: 'string' } } });
const keep = values.keep === undefined ? null : Number(values.keep);
if (keep !== null && !(Number.isInteger(keep) && keep > 0)) {
  console.error('--keep needs a number from 1.');
  process.exit(1);
}

try {
  const started = Date.now();
  const { folder, manifest } = await backup(usual);
  console.log(`Saved ${describe(manifest)} in ${seconds(started)} s: ${folder}`);
  if (keep !== null) {
    const old = await keepOnly(keep);
    console.log(`Deleted ${old.length} older ones.`);
  }
} catch (error) {
  console.error(`No backup was taken. ${error.message}`);
  process.exitCode = 1;
}
