# Phase 2, item B: automatic scheduled backups (design draft)

Status: **built, merged and verified (v1.1.0, 2026-12-19; in the client pilot).** Original status: proposal, not approved. Parent: `PHASE_2_PLAN.md`. One PR.

## Goal
Docket makes a backup by itself on a schedule, so a disk failure or bad edit does not lose the reminders, mails and attachments, without the user remembering to press "Back up now".

## What exists today (M8)
- `IBackupService.CreateBackupAsync`: SQLite `VACUUM INTO` plus a copy of `Emails/` into `Backups\backup-<UTC time>`, built under a temporary name and renamed when complete; guarded by a semaphore so two runs never overlap; ten newest kept (`BackupLayout.KeepCount = 10`, now `DefaultKeepCount`; the setting decides).
- `ReminderBackgroundService` already runs a loop (60 s default tick, wake signals after sleep/clock change). Backups are stored in the data folder, i.e. on the same disk as the data.
- **Finding:** `AppSettings.BackupRetentionCount` (default 10, validated 1 to 100) exists but nothing reads it; `Prune` uses the constant. This item should wire it up.

## Design
**Full backups, always.** Every backup, automatic or manual, is a complete copy: the whole database (every reminder, history row and setting, not a subset) plus the whole `Emails/` folder (all stored `.msg` files and attachments). "Backups to keep" (default 10) is the number of backup *folders* kept, each complete; it never limits how many reminders a backup contains. A test must prove that a backup of a data set with far more than 10 reminders restores all of them.

**Schedule (user decision: weekly, Monday or Friday).** Settings gets "Back up automatically": On/Off (default **on**) and a weekday choice, **Monday (default) or Friday**, plus the existing "Backups to keep". A backup is *due* when the most recent chosen weekday (local date) has passed since the newest automatic backup was made. It is checked at start and on each background tick and runs as soon as it is due, so a PC that was off on Monday backs up at the next start instead of skipping the week. No time-of-day setting. (A Daily option was in the first draft; dropped because the user asked for weekly.)

**Where the code goes.** A small Core class `BackupSchedule` (pure: given settings, the list of backups and now, is one due?) with unit tests using a fake clock. In Infrastructure a `ScheduledBackupService` (a second hosted service, not folded into the notification loop, to keep responsibilities apart) that checks at start (after a short delay so start-up is not slowed), then hourly and on wake, and calls `IBackupService`. Failures are logged and retried at the next check; a failure never stops the loop or the app.

**Telling automatic from manual.** Folder prefix `backup-auto-<time>` vs `backup-<time>`, or a marker file. Reason: retention should not let automatic backups push out a backup the user took by hand before a risky action. Proposal: retention counts automatic and manual backups **separately** (keep N automatic, keep manual until the user removes them or N manual). Needs care in `BackupLayout` name parsing, `ListBackups` and restore (restore must accept both prefixes; old `backup-` folders stay valid).

**Cost control.** The emails folder is copied in full each time. For a few hundred mails that is small, but it grows. Options: (a) full copy each time, as today (simple, proven, and what the user asked for: everything in every backup); (b) hard-link or skip unchanged files (unchanged `.msg` and attachments never change after import, so an incremental copy is safe, but it adds logic and risk). Recommendation: (a) for this PR, with the size shown in the backup list, and revisit if backups exceed a few GB. Disk-space check before a run (skip and log a warning if free space is below the data size plus margin) is cheap and included.

**Do not disturb the user.** Runs on a background thread, low priority, no UI. No toast on success. On repeated failure (3 in a row) one warning line on the Settings page ("Last automatic backup failed: ..."), not a popup. "Last backup: date" shown under the toggle.

**A second location.** The biggest real risk is that backups sit on the same disk. Proposal: an optional "Also copy backups to this folder" setting (for example a USB drive, OneDrive or a network share). This is valuable, but it is more scope (path validation, an unavailable drive, UNC paths, security checks that the path is not inside the data folder). Suggest it as a **separate follow-up item** unless the user wants it in this PR (decision 2).

**Security rules.** Backups contain the emails, so they are as sensitive as the data folder. No network calls. Logging: backup name, size, duration, counts; never contents. Paths stay under the data directory (or the validated second location).

## Interaction with restore
Restore stays manual and unchanged: it stages a marker and applies at next start. The automatic job must not run while a restore is staged (skip the check when a marker exists) and must not run during the start-up restore apply.

## Risks
| Risk | Plan |
|---|---|
| Backup runs while the user is importing or saving | `VACUUM INTO` is a consistent read; the existing gate prevents two backups at once; test with concurrent writes |
| Disk fills with backups | Retention honoured (fix the unused setting), size shown, free-space pre-check |
| Backup folder growth makes each run slow | Measure with a large synthetic data set; incremental copy only if needed |
| Silent failures nobody sees | "Last backup" and failure line in Settings; log full exception |
| Pruning removes the wrong folder | Prune only folders matching the backup name patterns; unit-tested; never touches `before-restore-` safety folders |
| Schedule untestable by waiting | Pure `BackupSchedule` with a fake clock; hosted service tested with a fake `TimeProvider` |

## Tests
Unit: `BackupSchedule` (never backed up, due, not due, Off, clock moved backwards, DST/time zone, newest backup unreadable). Integration (real SQLite and temp dirs): automatic run creates a backup and prunes by the two separate counts, failure is retried, retention setting is honoured, a restore marker blocks the run, disk-space skip. Manual on Windows: leave it running past an interval, check the folder and the Settings line, restore an automatic backup (round trip).

## Decisions (user, 2026-12-19)
1. Automatic backups on by default, weekly, on Monday or Friday (Monday default, weekday selectable).
2. The optional second backup folder (USB, OneDrive, share) is a separate follow-up item, not in this PR.
3. Automatic and manual backups have separate retention.
4. Every backup contains everything (database and all emails/attachments); full copy per backup.
Open: whether "keep 10" stays the default for each of the two retention counts (assumed yes).
