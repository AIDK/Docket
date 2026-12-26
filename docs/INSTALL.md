# Installing Docket

Docket is a Windows desktop app that turns Outlook emails into payment reminders. Everything stays on your PC.

## Requirements
- Windows 10 or 11, 64-bit. Nothing else to install: the .NET runtime is built into `Docket.exe`.
- **Classic Outlook** (Microsoft 365 desktop) for dragging emails in. The "new Outlook" cannot be dragged from. Saved `.msg` files work with either through the Import Email button.
- A screen of at least 1920 x 1080 (up to 150% scaling is supported).

## Install
1. Unzip `Docket-win-x64.zip` to a folder you will keep, for example `C:\Users\<you>\Docket`.
2. Double-click `Docket.exe`. Windows may show a SmartScreen warning because the app is not code-signed: choose **More info**, then **Run anyway**.
3. Do not run it as administrator. Dragging from Outlook into an elevated app is blocked by Windows.
4. Optional: in **Settings**, tick *Start Docket when I sign in to Windows*, and *Start in the tray*, then **Save settings**.

There is no installer and nothing is written outside your own profile. To remove Docket: untick the start-with-Windows setting and save, choose Exit in the tray menu, then delete the exe and (if you want to) the data folder.

## Where your data is
By default `%LOCALAPPDATA%\Docket\Data` unless a different folder was configured (Settings shows the exact path):
- `Database\reminders.db` the reminders
- `Emails\` the stored emails (`original.msg`) and attachments
- `Backups\` backups and the pre-update safety copies
- `Logs\` the daily log (never contains email text)

## Backups
**Settings > Backup > Back up now** copies the database and all stored emails into `Backups\backup-<date>-<time>`. Docket also backs up by itself once a week (Monday by default, or Friday; Settings > Backup) into `Backups\backup-auto-<date>-<time>`. Every backup is a complete copy of all reminders and all stored emails. "Backups to keep" (default 10) applies separately to automatic and manual backups, so automatic ones never replace yours. Docket also makes a copy of the database before it applies an update.

**Restore:** pick a backup in Settings and choose *Restore selected backup*. Docket closes; the next time you start it, it swaps in the backup. What you had before is kept in `Backups\before-restore-<date>-<time>` (database and emails), so a restore can itself be undone by hand (Docket never deletes these folders; delete them yourself once you are happy): close Docket, then copy `reminders.db` and the `Emails` folder from that folder back into `Database\` and the data folder.

To move to another PC: copy a backup folder into the new PC's `Backups` folder, start Docket, and restore it.

## Updating
Close Docket (tray menu > Exit Docket), replace `Docket.exe` with the new one, start it. The database is upgraded automatically after a safety copy.

If you unzip the new version into a different folder, start it from there once. When Start with Windows is on, Docket notices at start-up that the sign-in task still points at the old folder and fixes it by itself (the log says "recreating it"); you do not need to untick and save the setting. You can then delete the old folder.

## If something goes wrong
- Docket will not start: the message points to the log in `Logs\`. Your data is not touched.
- Notifications do not appear: check that Windows notifications and focus assist allow them; the bottom of the menu shows the state.
- Send the newest file in `Logs\` when asking for help.

## Version number (for whoever builds the release)
The version is set once, in `<Version>` in `src/Docket.Desktop/Docket.Desktop.csproj`. Raise it before every build that goes to the client (for example 1.0.1 to 1.0.2). It appears as a small label in the **Storage and about** card on **Settings** ("Docket version 1.0.2") and in the exe's file properties (Details tab), so you can tell which build the client runs.
