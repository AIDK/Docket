# M7 manual test checklist (Windows, Classic Outlook)

**Result (user, 2026-12-18, Classic Outlook machine):** verified: register, edit, open attachments and email, due dates, a past due date shows as overdue. **Notification pop-ups on that machine are still to be tested in the pilot starting 2026-12-19.**

Since M8, Settings > Testing > "Delete all test data" exists in Debug builds only, and `Run-Docket.cmd` builds Release. To use it between runs, start the app with `dotnet run --project src\Docket.Desktop -c Debug` (not elevated).

| # | Do this | Expected |
|---|---|---|
| 1 | Start Docket with an empty database | Dashboard: three tiles at 0, empty table with a hint, calendar on this month with today as a teal disc, "Nothing has happened yet", your initials in the top right (or no badge if Windows has no name) |
| 2 | Drag one email from Classic Outlook onto the dashboard drop zone | The zone outline turns thick teal while over it; the Import page opens with the registration form |
| 3 | Drag another email onto a list page (for example All Reminders) | Same: the Import page opens |
| 4 | Click Import Email, choose one or more saved .msg files (save one from Outlook first) | Same as a drop; the file you chose is unchanged |
| 5 | Choose a .txt file by renaming it to .msg | A clear failure message, nothing registered |
| 6 | Register three emails with due dates: yesterday, today, in 3 days (use Edit for old dates if needed) | Tiles show 1 / 1 / 1; table lists them soonest first with red, orange, mint bars; calendar shows red, orange and teal dots on those days |
| 7 | Drop an email, leave it waiting, click Dashboard | Orange banner "1 email is waiting for its due date." with Continue; Continue returns to the form |
| 8 | With a reminder open (detail) or Settings edited, drop an email | A question before leaving the page; No keeps the page, and the dashboard banner appears later |
| 9 | Click a day with a dot in the calendar; click it again | The table shows only that day ("Due on ..."), then all again; the arrows change month |
| 10 | Type part of a supplier or subject in the dashboard search, then in a list page search | The table / list narrows; "Clear" restores; a no-match search says so |
| 11 | On a list page, change the Sort box and the Ascending/Descending button | Rows reorder; Default order returns to soonest due |
| 12 | Mark one paid, then look at Recent Activity | "Marked as paid" with the supplier and "Today at ..." |
| 13 | Open a reminder, click "Open email in Outlook" | The stored .msg opens in Classic Outlook |
| 14 | Open a reminder with an attachment, click Open on it | Opens in its program; an .exe/.html/.docm attachment asks first |
| 15 | Menu | No "Import email" entry; counts beside Due Today / Upcoming / Overdue still right |
| 16 | Settings > Delete all test data > Yes | Everything is gone (dashboard empty, lists empty, Emails folder empty); settings kept |
| 17 | Window at the minimum size (1280 x 660) and at 150% scaling | Nothing is cut off; the dashboard scrolls |

Not covered by automated tests: items 2-5, 7-9, 13-14 (need Windows, Outlook or a display).
