# M5 manual test checklist (Windows)

**Result (2026-12-18): log checks passed. Resume from sleep, due-today by clock change and the 4+ digest were not run.**

M5 was checked through the log (toasts arrived with M6, see `M6_TEST_CHECKLIST.md`) (`Logs\docket-<date>.log` in the data folder) and the history table. Use a throw-away data folder (set `DOCKET_ROOT`, or use `Run-Docket.cmd` with test data). Turn the log's "Would notify" lines into your pass/fail evidence.

| # | Steps | Expected |
|---|---|---|
| 1 | Start Docket with no reminders. | Log: "Reminder background service started." No errors. |
| 2 | Register a reminder (any email) with due date today and "On the due date". In Settings set the notification time to a minute from now, Save. | Within the check interval after that minute: log "Notification check (timer): 1 notification(s) due", "Would notify: reminder <id> Reminder, subject ..." and "Notification <id> ... -> Skipped" (M5 stand-in sink; since M6 the outcome is Sent and a toast appears). |
| 3 | Wait two more check intervals. | The same reminder is not notified again. |
| 4 | Close Docket and start it again. | Log shows a startup check and no repeat for the same reminder. |
| 5 | Register a reminder due 3 days ago. | One Overdue "Would notify" line at the next check (not three). |
| 6 | Snooze a reminder until tomorrow. Change the Windows clock to tomorrow after the notification time (or wait). | After the snooze ends a Snoozed or Overdue line appears. |
| 7 | With Docket running, put the PC to sleep for a few minutes, wake it. | Log: "Wake signal received: resume from sleep. Checking now." followed by a check. |
| 8 | With Docket running, change the Windows time zone (or the clock). | Log: "Wake signal received: system time or time zone changed." **Unverified assumption:** Windows raises the time-changed event for a time-zone change; if no line appears for a zone change, tell me. |
| 9 | Register 4 reminders all due today with the notification time passed. | One digest ("Would notify (digest): 4 reminder(s)"), not four. |
| 10 | Mark a reminder paid or archive it before its notification time. | It is never notified. |
| 11 | Close Docket from the window with the check running (hard to time) and look at the log. | "Reminder background service stopped." The window closes within a few seconds. |
| 12 | Search the log for text from an email body, recipient addresses or attachment contents. | None present. Subject and sender appear. |

## Status (2026-12-18)
The user ran rows 1-4, 5, 10, 11 and 12 as log checks, plus a clock-change wake, and they passed. **Skipped by the user, so not run on Windows:** row 7 (sleep and wake; their PC cannot sleep), row 8's time-zone half, the due-today notification (needs a clock change) and row 9 (digest of 4 or more). These rules are covered by the automated tests only. Toasts now exist (M6); see `M6_TEST_CHECKLIST.md`.
