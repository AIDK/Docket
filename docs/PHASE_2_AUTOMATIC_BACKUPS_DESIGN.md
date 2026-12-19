# Phase 2, item B: automatic scheduled backups (design draft)

Status: **proposal, not approved. No code until the user approves.** Parent: `PHASE_2_PLAN.md`. One PR.

## Goal
Docket makes a backup by itself on a schedule, so a disk failure or bad edit does not lose the reminders, mails and attachments, without the user remembering to press "Back up now".

## What exists today (M8)
- `IBackupService.CreateBackupAsync`: SQLite `VACUUM INTO` plus a copy of `Emails/` into `Backups\backup-<UTC time>`, built under a temporary name and renamed when complete; guarded by a semaphore so two runs never overlap; ten newest kept (`BackupLayout.KeepCount = 10`).
- `ReminderBackgroundService` already runs a loop (60 s default tick, wake signals after sleep/clock change). Backups are stored in the data folder, i.e. on the same disk as the data.
- **Finding:** `AppSettings.BackupRetentionCount` (default 10, validated 1 to 100) exists but nothing reads it; `Prune` uses the constant. This item should wire it up.

## Design
**Schedule, kept simple.** Settings gets "Back up automatically": Off / Daily / Weekly (default **Weekly**, on for new installs, see decision 1), plus the existing "Backups to keep". A backup is *due* when the newest automatic backup is older than the interval (24 h or 7 days). No time-of-day setting: it is checked at start and on each background tick, and runs when due. This also handles a PC that is off at the scheduled time (it simply runs at the next start), which a fixed clock time would not.

**Where the code goes.** A small Core class `BackupSchedule` (pure: given settings, the list of backups and now, is one due?) with unit tests using a fake clock. In Infrastructure a `ScheduledBackupService` (a second hosted service, not folded into the notification loop, to keep responsibilities apart) that checks at start (after a short delay so start-up is not slowed), then hourly and on wake, and calls `IBackupService`. Failures are logged and retried at the next check; a failure never stops the loop or the app.

**Telling automatic from manual.** Folder prefix `backup-auto-<time>` vs `backup-<time>`, or a marker file. Reason: retention should not let automatic backups push out a backup the user took by hand before a risky action. Proposal: retention counts automatic and manual backups **separately** (keep N automatic, keep manual until the user removes them or N manual). Needs care in `BackupLayout` name parsing, `ListBackups` and restore (restore must accept both prefixes; old `backup-` folders stay valid).

**Cost control.** The emails folder is copied in full each time. For a few hundred mails that is small, but it grows. Options: (a) full copy each time, as today (simple, proven); (b) hard-link or skip unchanged files (unchanged `.msg` and attachments never change after import, so an incremental copy is safe, but it adds logic and risk). Recommendation: (a) for this PR, with the size shown in the backup list, and revisit if backups exceed a few GB. Disk-space check before a run (skip and log a warning if free space is below the data size plus margin) is cheap and included.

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

## Decisions needed from the user
1. Default for new installs and the existing user: automatic Weekly on, or Off until switched on? (Recommendation: on, weekly; Daily is available.)
2. Include the optional second backup folder in this PR, or as a follow-up item (recommended)?
3. Keep automatic and manual retention separate (recommended)?
4. Is a full copy per backup acceptable for now?
