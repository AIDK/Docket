# M8 manual test checklist (Windows)

**Status (2026-12-18): not yet run. The pilot install is planned for 2026-12-19.**

Build with `Publish-Docket.cmd` (Release). Run the exe from `publish\` or unzip `dist\Docket-win-x64.zip`. Not elevated.

| # | Do this | Expected |
|---|---|---|
| 1 | Open Settings in the published exe | Sections: reminder time, long-overdue, starting, data folder, **Backup**. **No "Testing" section and no "Delete all test data" button** |
| 2 | Register two emails, then Settings > Back up now | "Backup created (x KB)"; the list shows it; `Backups\backup-…\` holds `reminders.db` and `Emails\` |
| 3 | Archive and delete one reminder permanently; add a third | Lists change |
| 4 | Pick the backup, Restore selected backup, confirm | Docket closes |
| 5 | Start Docket again | A message says the backup was restored; the two original reminders are back, the third is gone; their emails and attachments open; `Backups\before-restore-…` exists |
| 6 | Make 11 backups (different minutes) | Only the 10 newest manual backups are listed (automatic ones are counted separately since Phase 2) |
| 7 | Rename a backup's `reminders.db` away, open Settings | That backup is no longer listed |
| 8 | **Clean machine or VM with no .NET installed:** unzip, run `Docket.exe` | Starts; window, tray icon (Docket logo), Settings work |
| 9 | On that machine: tick Start with Windows + Save, sign out and in | Docket starts in the tray; untick afterwards |
| 9a | (v1.5.7) With Start with Windows on, exit Docket, unzip the same version to a second folder and start Docket from there; wait a few seconds; open Task Scheduler (taskschd.msc) > Task Scheduler Library > Docket > Actions | The action now shows the second folder's `Docket.exe` (the first one was replaced). The log has "starts a different program; recreating it" with both paths, then "Start-up task check: Repaired". Starting again from the same folder logs "AlreadyCurrent". Sign out and in: Docket starts in the tray. |
| 9b | (v1.5.7) With Start with Windows on, delete the Docket task in Task Scheduler, start Docket | The task is back (log: "is missing although Start with Windows is on"). With Start with Windows off (and also off in the saved settings), Docket never creates or changes the task. |
| 10 | On that machine: trigger a notification (reminder due today, or clock change) | A toast appears with Snooze, Mark as paid and Open Docket |
| 11 | Look at the exe in Explorer, the taskbar, the window title bar, the tray and the sidebar | The Docket icon/logo everywhere, sharp at 100%, 150% and 200% |
| 12 | Kill Docket during a backup (large data), start it again | Starts normally; no half backup is listed |

Not run on Windows in earlier milestones (user decision): M5 sleep/wake, due-today by clock change and the 4+ digest (see `M5_TEST_CHECKLIST.md`).
