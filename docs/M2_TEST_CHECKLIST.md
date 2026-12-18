# M2 manual test checklist (Windows)

**Historical (M2). The app has changed since: the menu has no Import email entry, counts and the Docket logo are shown.**

Automated tests cover Core rules, the database, settings, bootstrap and encoding (`dotnet test Docket.sln`). WPF could not be run on the build machine, so the following need a person on Windows 11. Run the app **non-elevated**.

Get the app: double-click `Run-Docket.cmd` (builds and starts it; needs the .NET 10 SDK on the dev machine), or `Publish-Docket.cmd` to create one self-contained file, `publish\Docket.exe` (no .NET needed; copy that single file to another PC).

1. App starts, a window titled "Docket" opens on a near-white background; no error dialog.
2. Left navigation sits on a mint panel and shows a teal "D" mark above the word "Docket", then, each with an outline icon: Dashboard, Due Today, Upcoming, Overdue, All Reminders, Paid, Archive, Import email, with Settings pinned at the bottom (no group labels). No counts are shown (nothing registered yet).
3. Dashboard is selected on start (semibold, a mint pill with a teal bar at its left). Click each entry: the selected one gets the pill and bar, and the right side shows the page title and a one-line placeholder. Hovering an entry shows the mint pill.
4. Tab key reaches the navigation entries and a navy focus outline is visible (it follows the pill); Enter or Space activates one.
5. Settings: reminder time shows 09:00, long-overdue shows 30, data folder shows `%LocalAppData%\Docket\Data`. Fields are white rounded boxes with a thin border; the border turns teal and thicker while focused.
6. Enter `25:99` and Save: a red message appears and nothing is saved. Enter `0` days and Save: red message. Enter `07:45` and `45` and Save: "Saved." appears. Open another page and come back, or restart the app: the values persist.
7. Data folder contains `Database\reminders.db`, `Emails\`, `Backups\`, `Logs\docket-YYYYMMDD.log`; `%LocalAppData%\Docket\bootstrap.json` is NOT created until the folder is changed (expected).
8. The log file contains startup lines and no email text.
9. Window resize down to its minimum (900 x 600) and display scaling 125 percent and 150 percent: nothing is clipped; text is crisp.
10. Close the window: the process exits (check Task Manager).
11. Fonts: all text in Segoe UI Variable (no serif). Colours look like docs/mockups/mint-dashboard.png (sidebar and styling; the page content is still placeholder) (mint sidebar, teal buttons, navy titles). Nav items show outline icons; the Import page has a dashed mint drop outline.

Please report anything that looks different from the mockups, with a screenshot.
