# ADR-003: Background processing, notifications and startup

Status: **Accepted** (M5 implemented the processing; Task Scheduler startup, tray and toasts follow in M6)

## Decision
- `ReminderBackgroundService : BackgroundService` hosted inside the desktop app via the generic host. No Windows Service (cannot show interactive toasts in the user session).
- Polling loop with `PeriodicTimer` (default 60 s, configurable); each tick queries the database for due, unsent, unsnoozed reminders. No in-memory schedule is trusted as the source of truth, so restarts and missed periods recover for free.
- Time via injected `TimeProvider`; local-time evaluation each tick (handles DST and time-zone changes). Also re-evaluate immediately on `SystemEvents.PowerModeChanged` resume and `TimeChanged`.
- At-most-once delivery: insert `NotificationHistory` (unique key) before showing the toast.
- Errors in one tick are logged and never kill the loop.
- Startup: per-user Task Scheduler task with logon trigger (current user, limited rights, "start minimised" argument), created/removed from Settings. Single-instance mutex prevents duplicates. Task Scheduler is chosen as specified; fallback is HKCU Run key.
- Closing the window hides to tray; explicit Exit stops the host gracefully (cancel token, finish in-flight DB write).

## Consequences
Notifications only occur while the user is logged in and Docket is running (acceptable for a per-user desktop tool; documented). Polling is simple and testable at the cost of up-to-one-interval latency.

## Alternatives
Per-reminder timers (lost on restart, DST bugs); Windows scheduled toasts (hard to reconcile with edits); Windows Service (rejected).

## Implementation notes (M5)
- Core `NotificationPlanner` picks the latest due slot per reminder; Infrastructure `NotificationEngine` does one pass; `ReminderBackgroundService` loops. Delivery goes through `INotificationSink` (M6 adds the toast sink).
- Duplicate key `(PaymentReminderId, NotificationType, ScheduledDate)`: for Reminder and Overdue `ScheduledDate` is the local date of the slot (midnight, Kind=Utc, unconverted); for Snoozed it is the snooze end instant. A notify-time change cannot resend a slot, and a time-zone change cannot either as long as the local date does not change; a zone change that moves "today" to another date can produce one extra daily overdue notice (accepted).
- Wake signals (`IWakeSignal`): `SystemEvents.PowerModeChanged` (resume) and `SystemEvents.TimeChanged`; the latter clears `TimeZoneInfo` caches first. A Snoozed notification can be followed the same day by the regular slot (accepted).
- A failed delivery stays Failed; it is not retried. A due slot is only ever sent once.
- Rows left Pending by a crash are deleted at the next startup so the slot is planned and delivered again (a rare duplicate rather than a lost notice). Failed and Skipped rows still block their slot. **M6 must delete Skipped rows (written by the M5 stand-in) when the toast sink is installed, and decide a retry policy for Failed rows.**
- The loop runs on the thread pool, never on the UI thread. Shutdown waits up to 5 s on the UI thread in `OnExit` (process is ending).
- `NotificationType.DueToday` (added 2026-12-18, user decision): one notification on the due date when it is not also the reminder date.
