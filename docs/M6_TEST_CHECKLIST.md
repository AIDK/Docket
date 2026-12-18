# M6 manual test checklist (Windows)

**Result (2026-12-18): toasts, buttons, tray and Settings checkboxes verified by the user. A real sign-in start was not tested.**

Toasts, the tray and the scheduled task cannot be tested off Windows. None of these checks needs sleep or a clock change. Use a throw-away data folder if you like (`DOCKET_ROOT`), or your real one: the checks only add and then remove a few reminders. Run Docket **not elevated**.

Tip for getting a toast quickly: register any email (or use sample data) with due date today and "On the due date", then in Settings set the reminder time to a minute from now and Save. The toast appears within a minute after that.

| # | Steps | Expected |
|---|---|---|
| 1 | Start Docket. Look at the bottom of the left menu. | Under Settings: small grey text "Running in background", "Notifications on", and a teal "Minimise to tray" link (no card). |
| 2 | Make a reminder due today (tip above) and wait. | A Windows toast: the supplier (or sender) in bold, the email subject, "Due today. Due <date>". It is headed "Docket". No email text or amounts. Log: `Notification <id> ... -> Sent`. |
| 3 | Hover the toast. | A drop-down ("Snooze until tomorrow") and buttons Snooze, Mark as paid, Open Docket. |
| 4 | Click **Mark as paid** (Docket running, window open or hidden). | The reminder moves to Paid (the lists update if the window is open). Log: `Toast activated: MarkPaid` then `marked paid`. |
| 5 | Make another reminder due today; on its toast choose "Snooze for 3 days" and click **Snooze**. | The reminder leaves Due Today; its detail shows the snooze end. |
| 6 | Make another; click the toast body (or Open Docket). | The Docket window comes forward (restored if it was in the tray). |
| 7 | With a toast still in the Action Center, exit Docket from the tray menu. Click **Mark as paid** on that toast. | Windows starts Docket in the tray with no window; the reminder becomes Paid (log: `Toast activated`, `marked paid`). Open Docket from the tray to see it. |
| 8 | Click the window's X. | The window disappears; the tray icon stays; the log says `Main window hidden to the tray.` The footer's "Minimise to tray" does the same. |
| 9 | Click the tray icon (or tray menu > Open Docket). | The window returns. |
| 10 | Start Docket.exe again while it runs. | No second window opens: the first one comes forward. Task Manager shows one Docket. |
| 11 | Tray menu > Exit Docket. | The icon disappears; the process ends; the log ends with `Reminder background service stopped.` |
| 12 | Settings: tick "Start Docket when I sign in to Windows" (leave the other unticked) and Save. Open Task Scheduler (taskschd.msc) and find the `Docket` task. | Saved without an admin prompt or error. The task has a "When I log on" trigger for you, runs with limited rights, and points at your Docket.exe. |
| 13 | Tick "Start in the tray, without opening the window" and Save; check the task again. | Its action has the argument `--minimised`. |
| 14 | Sign out and back in (or restart). | After about 10 seconds Docket runs in the tray with no window (with the tray option on), and toasts still arrive. |
| 15 | Untick "Start Docket when I sign in" and Save. | The `Docket` task is gone from Task Scheduler. Opening Settings again shows it unticked. |
| 16 | Windows Settings > System > Notifications > Docket: turn it off, then bring the Docket window forward. | The footer line turns red: "Windows notifications are off". Turn it back on: the line returns to "Notifications on". |
| 17 | After the earlier checks, search the log for email body text, recipient addresses or attachment contents. | None. Subject and sender appear. |

Not testable by me, and not part of this list: Focus Assist / Do Not Disturb hiding a toast (the notification is still recorded as Sent and the item shows in the app).

## Status (2026-12-18)
The user verified toasts, Snooze, Mark as paid, Open Docket, tray and Exit, the Settings checkboxes (task created and removed) and the footer. **Not tested:** row 14, a real sign-out or restart start through the scheduled task. A leftover test task was removed.
