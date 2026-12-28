# Backup and restore

Requires Node.js 24 or newer, and a running Caliber.

    node backup/backup.mjs                                         saves everything, while people go on working
    node backup/restore.mjs backups/2026-12-29-101500              checks a backup and changes nothing
    node backup/restore.mjs backups/2026-12-29-101500 --replace    replaces all present data with it
    node backup/prove.mjs                                          proves that a backup comes back, in a separate copy

A backup is a folder in `backups/` with three files: the database of SQL Server, the one of MongoDB, and a manifest with their checksums and the number of rows in every table. A folder without a manifest is not complete.

## What is saved

| Data | Saved | Why |
| --- | --- | --- |
| Accounts, questions, assessments, answers, points, opinions | yes | SQL Server is the source of truth |
| Reports and recordings | yes | MongoDB has the details |
| The queue in Redis | no | The api sends again whatever still waits for a verdict |
| `.env` with the passwords and the key | **no** | A thief of the backup would get them as well. Keep them in a password manager |

Nothing in the data depends on `.env`. A backup also comes back into a Caliber with new passwords.

## What gets lost

Everything after the last backup. With one backup every night, that can be a day of work, so **take one more right after an important test day**.

## How often, and for how long

Every night is a good start. `--keep 14` deletes older backups, so only the newest 14 stay.

On Windows, in a terminal of an administrator, with the right folder:

    schtasks /Create /TN "Caliber backup" /SC DAILY /ST 03:00 /TR "cmd /c cd /d C:\caliber && node backup\backup.mjs --keep 14"

On Linux, in `crontab -e`:

    0 3 * * * cd /srv/caliber && node backup/backup.mjs --keep 14

**A backup on the same disk does not survive the disk.** Copy the folder to another place, for example an external disk or a storage service. It contains names, email addresses and programs of candidates and is not encrypted, so the other place has to be encrypted and closed to others.

## After a restore

1. Sign in, open an assessment and look at its results.
2. **Delete again whoever was deleted by hand after the backup was taken.** The backup does not know about it. What is due by its days, the api deletes by itself within an hour.
3. Give more time to candidates whose clock ran during the failure. The recruiter does that in the list of invitations.
4. Some people may have to sign in again.

When it went wrong, or when it was the wrong backup: the data from before is in the folder that ends with `-before-restore`, and comes back in the same way. If the present database is so broken that it cannot be saved, `--without-saving` skips that.

## On another computer

1. Get the same version of Caliber or a newer one. An older one refuses the backup, and a newer one brings the data up to date by itself.
2. Write a new `.env` and start: `docker compose up -d --build --wait`.
3. Copy the folder of the backup into `backups/`, and restore it with `--replace`.
4. Sign in with the accounts of the backup. The Admin of the new `.env` is gone, because the old one is back.

## Why to believe it

`node backup/prove.mjs` takes about five minutes. It fills a copy of Caliber with invented candidates, saves it, destroys it together with its data, and restores it into a new one with other passwords. Then it compares every answer about results, reports and recordings, and waits for the verdict of a program that was still in the queue. At the end, it does the same with a backup of the usual Caliber and counts the rows of every table. The usual one is only read. It stops meanwhile, because the copy needs the memory.
