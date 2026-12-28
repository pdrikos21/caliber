/**
 * Replaces the data of Caliber with that of a backup.
 *
 *   node backup/restore.mjs backups/2026-12-29-101500             checks the backup and changes nothing
 *   node backup/restore.mjs backups/2026-12-29-101500 --replace   replaces all data
 *
 * The present data is saved first. "--without-saving" skips that, for a database that is broken.
 */
import { resolve } from 'node:path';
import { parseArgs } from 'node:util';

import { backup, check, describe, restore, seconds, usual } from './store.mjs';

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: { replace: { type: 'boolean', default: false }, 'without-saving': { type: 'boolean', default: false } },
});
if (positionals.length !== 1) {
  console.error('Which backup? For example: node backup/restore.mjs backups/2026-12-29-101500');
  process.exit(1);
}

let saved = null;
try {
  const folder = resolve(positionals[0]);
  const manifest = await check(folder);
  console.log(`The backup of ${new Date(manifest.takenAt).toLocaleString('en-GB')} is complete: ${describe(manifest)}.`);
  if (!values.replace) {
    console.log('Nothing was changed. With --replace, it takes the place of all present data.');
  } else {
    if (!values['without-saving']) {
      saved = (await backup(usual, '-before-restore')).folder;
      console.log(`The present data is saved in ${saved}`);
    }
    const started = Date.now();
    await restore(usual, folder);
    console.log(`Restored in ${seconds(started)} s. docs/backup.md says what to look at now.`);
  }
} catch (error) {
  console.error(error.message);
  if (saved) {
    console.error(`Caliber may be stopped now. The way back: node backup/restore.mjs "${saved}" --replace --without-saving`);
  } else if (values['without-saving']) {
    console.error('Caliber may be stopped now. Once the reason is gone, the same command can run again.');
  }
  process.exitCode = 1;
}
