# ADR 0038: A backup counts when it came back

Status: accepted (2026-12-28)

## Context

Caliber runs on one machine. When its disk ends, the work of recruiters and candidates ends with it. The data is in two databases that know nothing about each other, and a script that writes files every night proves nothing: most broken backups are found on the day when somebody needs them.

## Decision

**One command saves both databases into one folder, while people go on working.** SQL Server and MongoDB each use their own tool, inside their own container. Nothing has to be installed, and no password leaves the container.

**MongoDB is saved first and SQL Server second.** There is no common moment for both. A submission without its report is a case that Caliber shows every day. A report without its submission would belong to nobody, and nobody could delete it any more (ADR 0031).

**Redis is not saved.** The outbox in SQL Server knows every submission without a verdict, and the api sends lost jobs again (ADR 0037). After a restore, the queue is emptied, because it belongs to other data.

**The manifest is written last.** It holds the checksum of both files, the last migration and the number of rows in every table. A folder without it is not a backup, so one that broke off in the middle is never mistaken for a good one.

**A restore checks everything first and saves the present data second.** Only then does it replace anything, and only with `--replace`. Whoever takes the wrong folder can go back.

**A program proves the whole way.** It destroys a copy of Caliber, restores it into a new one with other passwords, and compares what a company reads before and after. It also restores the backup of the usual Caliber into that copy.

## Consequences

- Everything after the last backup is lost. A backup every night can cost a day.
- A backup knows people who were deleted later. The api deletes again whoever is due by the days of the assessment, but not whoever was deleted by hand. `docs/backup.md` says so, and `--keep` limits how long such data lives on.
- Nobody can work during a restore.
- An old backup fits a newer Caliber, because the migrations run at the next start. The other way round it is refused.

## Decided against

- Copying the volumes of Docker. The databases would have to stop, and the files fit only the same version.
- Backups of the log of SQL Server every few minutes. They would lose minutes instead of a day, but MongoDB alone, without a replica set, cannot do the same, and somebody would have to look after them.
- Encrypting the files here. The key would have to be somewhere, and a lost key is a lost backup. An encrypted disk does it better.
- A button in the web app. Whoever may press it could take all data of all companies along.
