# ADR-003: Background processing, notifications and startup

Status: **Proposed**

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
