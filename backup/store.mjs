/**
 * What a backup is, how it is taken, and how it comes back. Every function gets "compose", which
 * runs a command of Docker Compose for one Caliber: for the usual one, or for a copy with its own data.
 */
import { createHash } from 'node:crypto';
import { createReadStream, existsSync } from 'node:fs';
import { mkdir, readFile, readdir, rm, stat, writeFile } from 'node:fs/promises';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

import { run } from '../measure/stack.mjs';

const ROOT = dirname(dirname(fileURLToPath(import.meta.url)));
const FOLDER = join(ROOT, 'backups');
const MIGRATIONS = join(ROOT, 'api', 'src', 'Caliber.Infrastructure', 'Migrations');
const SQL_FILE = 'caliber.bak';
const MONGO_FILE = 'caliber.archive.gz';
const MANIFEST = 'manifest.json';
/** The names that this tool gives, so it never deletes anything else. */
const NAME = /^\d{4}-\d\d-\d\d-\d{6}(-before-restore)?$/;

/** The Caliber that people work with. */
export const usual = (...args) => run('docker', ['compose', ...args]);

export const seconds = (since) => ((Date.now() - since) / 1000).toFixed(0);
export const megabytes = (bytes) => (bytes / 1024 ** 2).toFixed(1);

// The passwords stay inside the containers. The shell there reads them, and nothing here knows them.
const sql = (compose, query, database = 'master') =>
  compose(
    'exec', '-T', 'sqlserver', 'sh', '-c',
    '/opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -I -b -W -d "$0" -Q "$1"',
    database, query,
  );
const LOGIN = '-u "$MONGO_INITDB_ROOT_USERNAME" -p "$MONGO_INITDB_ROOT_PASSWORD" --authenticationDatabase admin';
const mongo = (compose, command, ...args) =>
  compose('exec', '-T', 'mongodb', 'sh', '-c', command.replace('LOGIN', () => LOGIN), ...args);

/** Compose takes a colon in a path for the name of a service, so "C:\..." is given from here on. */
const local = (path) => relative(ROOT, path).replaceAll('\\', '/');

async function hash(path) {
  const sum = createHash('sha256');
  for await (const part of createReadStream(path)) {
    sum.update(part);
  }
  return sum.digest('hex');
}

const amounts = (text) =>
  Object.fromEntries([...text.matchAll(/^(\w+)\|(\d+)\s*$/gm)].map(([, name, amount]) => [name, Number(amount)]));

/** How many rows every table has, and how many documents every collection. */
export async function count(compose) {
  const rows = await sql(
    compose,
    `SET NOCOUNT ON;
     DECLARE @all nvarchar(max) = (
       SELECT STRING_AGG(CAST(N'SELECT ''' + name + N'|'' + CAST(COUNT_BIG(*) AS varchar(20)) FROM ' + QUOTENAME(name) AS nvarchar(max)), N' UNION ALL ')
       FROM sys.tables);
     EXEC (@all);`,
    'Caliber',
  );
  const documents = await mongo(
    compose,
    'mongosh --quiet LOGIN --eval "$0"',
    'const all = db.getSiblingDB("caliber"); all.getCollectionNames().sort().forEach((name) => print(name + "|" + all.getCollection(name).countDocuments({})));',
  );
  return { rows: amounts(rows), documents: amounts(documents) };
}

/** Lets SQL Server read every page of its database and look for damage. It throws when it finds some. */
export const inspect = (compose) => sql(compose, 'DBCC CHECKDB (N\'Caliber\') WITH NO_INFOMSGS;');

/**
 * Saves both databases while people go on working. The manifest is written at the very end, so a
 * folder without one is not a backup.
 */
export async function backup(compose, suffix = '') {
  const now = new Date();
  // The clock of this computer, because people look for "yesterday evening".
  const stamp = new Date(now - now.getTimezoneOffset() * 60_000).toISOString().slice(0, 19).replace('T', '-').replaceAll(':', '');
  const folder = join(FOLDER, `${stamp}${suffix}`);
  const inSql = `/var/opt/mssql/backup/${stamp}.bak`;
  const inMongo = `/tmp/${stamp}.archive.gz`;
  await mkdir(folder, { recursive: true, mode: 0o700 });
  try {
    // MongoDB first. A submission without its report is a case that Caliber knows, and a report
    // without its submission would stay behind when somebody asks to be forgotten.
    await mongo(compose, 'mongodump --quiet LOGIN --db caliber --gzip --archive="$0"', inMongo);
    await compose('cp', `mongodb:${inMongo}`, local(join(folder, MONGO_FILE)));

    await compose('exec', '-T', 'sqlserver', 'mkdir', '-p', '/var/opt/mssql/backup');
    // COPY_ONLY leaves alone whatever other backups somebody takes. CHECKSUM finds damaged pages now
    // and not on the day when the backup is needed.
    await sql(
      compose,
      `BACKUP DATABASE [Caliber] TO DISK = N'${inSql}' WITH FORMAT, COPY_ONLY, CHECKSUM;
       RESTORE VERIFYONLY FROM DISK = N'${inSql}' WITH CHECKSUM;`,
    );
    await compose('cp', `sqlserver:${inSql}`, local(join(folder, SQL_FILE)));

    const [migration] = (await sql(compose, 'SET NOCOUNT ON; SELECT MAX(MigrationId) FROM [__EFMigrationsHistory];', 'Caliber')).match(/\d{14}_\w+/);
    const files = {};
    for (const name of [SQL_FILE, MONGO_FILE]) {
      const path = join(folder, name);
      files[name] = { bytes: (await stat(path)).size, sha256: await hash(path) };
    }
    const manifest = { format: 1, takenAt: now.toISOString(), migration, files, ...(await count(compose)) };
    await writeFile(join(folder, MANIFEST), `${JSON.stringify(manifest, null, 2)}\n`);
    return { folder, manifest };
  } catch (error) {
    await rm(folder, { recursive: true, force: true, maxRetries: 5 });
    throw error;
  } finally {
    // Personal data must not stay behind in the containers. A failure here must not hide the real one.
    await compose('exec', '-T', '-u', 'root', 'sqlserver', 'rm', '-f', inSql).catch(() => {});
    await compose('exec', '-T', 'mongodb', 'rm', '-f', inMongo).catch(() => {});
  }
}

/** Reads a backup and compares it with its own manifest. Throws before anything is touched. */
export async function check(folder) {
  const path = join(folder, MANIFEST);
  if (!existsSync(path)) {
    throw new Error(`${folder} is not a backup: it has no ${MANIFEST}.`);
  }
  const manifest = JSON.parse(await readFile(path, 'utf8'));
  if (manifest.format !== 1) {
    throw new Error(`This version of Caliber does not know backups of format ${manifest.format}.`);
  }
  for (const name of [SQL_FILE, MONGO_FILE]) {
    if (!existsSync(join(folder, name)) || (await hash(join(folder, name))) !== manifest.files[name]?.sha256) {
      throw new Error(`${name} is missing or damaged. Take another backup.`);
    }
  }
  // An older backup is brought up to date by the api when it starts. The way back does not exist.
  if (!existsSync(join(MIGRATIONS, `${manifest.migration}.cs`))) {
    throw new Error(`The backup is newer than this version of Caliber, which does not know "${manifest.migration}".`);
  }
  return manifest;
}

/** Replaces all data with that of a backup. Nobody can work meanwhile. */
export async function restore(compose, folder) {
  const manifest = await check(folder);
  const inSql = '/var/opt/mssql/backup/restore.bak';
  const inMongo = '/tmp/restore.archive.gz';
  await compose('stop', 'api', 'runner');
  try {
    await compose('exec', '-T', 'sqlserver', 'mkdir', '-p', '/var/opt/mssql/backup');
    await compose('cp', local(join(folder, SQL_FILE)), `sqlserver:${inSql}`);
    await compose('cp', local(join(folder, MONGO_FILE)), `mongodb:${inMongo}`);
    // A copied file belongs to root, and SQL Server is somebody else.
    await compose('exec', '-T', '-u', 'root', 'sqlserver', 'chmod', '644', inSql);
    await sql(compose, `RESTORE VERIFYONLY FROM DISK = N'${inSql}' WITH CHECKSUM;`);

    await sql(
      compose,
      `IF DB_ID(N'Caliber') IS NOT NULL ALTER DATABASE [Caliber] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
       RESTORE DATABASE [Caliber] FROM DISK = N'${inSql}' WITH REPLACE, CHECKSUM;
       ALTER DATABASE [Caliber] SET MULTI_USER;`,
    );
    // "--drop" alone would leave collections behind that the backup does not know.
    await mongo(compose, 'mongosh --quiet LOGIN --eval "$0"', 'db.getSiblingDB("caliber").dropDatabase()');
    await mongo(compose, 'mongorestore --quiet LOGIN --nsInclude "caliber.*" --drop --gzip --archive="$0"', inMongo);
    // The queue belongs to the data of a moment ago. The api sends again whatever waits for a
    // verdict in the restored data (ADR 0037).
    await compose('exec', '-T', 'redis', 'redis-cli', 'flushall');
  } finally {
    await compose('exec', '-T', '-u', 'root', 'sqlserver', 'rm', '-f', inSql).catch(() => {});
    await compose('exec', '-T', 'mongodb', 'rm', '-f', inMongo).catch(() => {});
  }
  await compose('up', '-d', '--no-build', '--wait');
  return manifest;
}

/** Deletes the oldest backups until only so many are left. Returns the names of the deleted ones. */
export async function keepOnly(amount) {
  const names = (await readdir(FOLDER)).filter((name) => NAME.test(name) && existsSync(join(FOLDER, name, MANIFEST))).sort();
  const old = names.slice(0, Math.max(0, names.length - amount));
  await Promise.all(old.map((name) => rm(join(FOLDER, name), { recursive: true, maxRetries: 5 })));
  return old;
}

/** The size of a backup in one sentence. */
export const describe = ({ files, rows, documents }) => {
  const sum = (numbers) => Object.values(numbers).reduce((all, one) => all + one, 0);
  return `${sum(rows)} rows (${megabytes(files[SQL_FILE].bytes)} MB) and ${sum(documents)} documents (${megabytes(files[MONGO_FILE].bytes)} MB)`;
};
