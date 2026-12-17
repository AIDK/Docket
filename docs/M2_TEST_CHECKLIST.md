# M2 manual test checklist (Windows)

Automated tests cover Core rules, the database, settings, bootstrap and encoding (`dotnet test Docket.sln`). WPF could not be run on the build machine, so the following need a person on Windows 11. Run the app **non-elevated**.

Get the app: double-click `Run-Docket.cmd` (builds and starts it; needs the .NET 10 SDK on the dev machine), or `Publish-Docket.cmd` to create one self-contained file, `publish\Docket.exe` (no .NET needed; copy that single file to another PC).

1. App starts, a window titled "Docket" opens on a paper-coloured background; no error dialog.
2. Left navigation shows the wordmark "Docket" with a red full stop, then Today, Overdue, Upcoming, Everything, a small "FILED" label, Paid, Archive, and Settings at the bottom. No counts are shown (nothing registered yet).
3. Today is selected on start (bold, short dark bar at its left). Click each entry: the selected one becomes bold with the bar, the right side shows the page title and a one-line placeholder.
4. Tab key reaches the navigation entries and a dark focus outline is visible; Enter or Space activates one.
5. Settings: reminder time shows 09:00, long-overdue shows 30, data folder shows `%LocalAppData%\Docket\Data`. Fields are underline style, thicker underline while focused.
6. Enter `25:99` and Save: a red message appears and nothing is saved. Enter `0` days and Save: red message. Enter `07:45` and `45` and Save: "Saved." appears. Open another page and come back, or restart the app: the values persist.
7. Data folder contains `Database\reminders.db`, `Emails\`, `Backups\`, `Logs\docket-YYYYMMDD.log`; `%LocalAppData%\Docket\bootstrap.json` is NOT created until the folder is changed (expected).
8. The log file contains startup lines and no email text.
9. Window resize down to its minimum (900 x 600) and display scaling 125 percent and 150 percent: nothing is clipped; text is crisp.
10. Close the window: the process exits (check Task Manager).
11. Fonts: titles in Georgia, UI text in Segoe UI. Colours look like docs/mockups J and K (paper `#F8F5EF`, brand red `#A71E22`).

Please report anything that looks different from the mockups, with a screenshot.
