# Phase 2 automatic backups: manual test checklist (Windows)

Status: **run by the user on 2026-12-19: backups and the automatic backup work.** Steps 5 and 10 (clock change, full disk) were not run. Use the pilot-style build from the PR branch (`dotnet run --project src/Docket.Desktop` closes the tray copy first). Use a copy of real data or sample data; backups hold everything.

1. Settings > Backup shows: "Back up automatically, once a week" (ticked), Monday/Friday (Monday chosen), a line about the last automatic backup, "Backups to keep" (10). The page opens without errors.
2. Start Docket fresh (no automatic backup yet). About 2 to 3 minutes later `Backups\backup-auto-<date>-<time>` appears and Settings (reopen the page) says "Last automatic backup: <that time>". The log has "Automatic backup is due" and "Backup created".
3. The automatic backup contains `reminders.db` and the `Emails` folder, and its size is about the same as a manual one (Back up now). The restore list shows it as "(automatic, ...)".
4. Leave Docket running or restart it the same day: no second automatic backup.
5. Change the Windows date to the next Monday (or Friday if chosen) and wait up to 30 minutes, or restart Docket: one new automatic backup is made. (Skip if moving the clock is hard, as before; it is covered by automated tests.)
6. Untick the checkbox, Save: no more automatic backups. Tick it again and Save.
7. Choose Friday, Save, reopen Settings: Friday is still chosen.
8. Backups to keep: set 2, Save, make 3 manual backups: only the 2 newest manual backups remain; automatic backups are not affected by manual ones and the other way round. Enter 0 or "abc": a clear error, nothing saved.
9. Restore an automatic backup (Restore selected backup), restart: all reminders and emails are back. Compare the reminder count with before.
10. Disk full (optional, hard to test): if free space is below the data size, the log shows "Not enough free disk space" and Settings says the automatic backups failed after three tries.
11. Docket start-up is not slowed by the first two minutes (the window opens as fast as before).
