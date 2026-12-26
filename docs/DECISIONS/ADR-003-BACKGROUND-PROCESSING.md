# ADR-003: Background processing, notifications and startup

Status: **Accepted** (M5 implemented the processing; M6 implemented toasts, tray, single instance and Task Scheduler startup)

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
- (M5) A failed delivery stayed Failed and was not retried; **superseded in M6**: Failed rows are retried once per start of Docket (see M6 notes).
- Rows left Pending by a crash are deleted at the next startup so the slot is planned and delivered again (a rare duplicate rather than a lost notice). Failed and Skipped rows blocked their slot in M5; both carry-overs were resolved in M6 (see below).
- The loop runs on the thread pool, never on the UI thread. Shutdown waits up to 5 s on the UI thread in `OnExit` (process is ending).
- `NotificationType.DueToday` (added 2026-12-18, user decision): one notification on the due date when it is not also the reminder date.

## Implementation notes (M6)
- **Startup task:** `TaskSchedulerStartupRegistration` drives the built-in `schtasks.exe` (`/Create /XML /F`, `/Delete /F`, `/Query`) with a generated definition: logon trigger for this user only with a 10 s delay (the taskbar must exist before the tray icon is added), principal = this user, `InteractiveToken`, `LeastPrivilege` (never elevated), no execution time limit, runs on battery, `IgnoreNew`. Task name `Docket`. `--minimised` is passed only when "Start in the tray" is ticked. Chosen over the TaskScheduler NuGet package to avoid a dependency; the HKCU `Run` key stays the fallback if a policy forbids the task (not built).
- **Only the Save button changes the task.** Nothing at startup creates, rewrites or deletes it (found in review: a screenshot run or a debug build would otherwise overwrite the real task, which is global to the user). The Settings page reads the task's existence from Windows each time it opens.
- **Tray:** closing the window hides it; the process ends only through tray Exit, Windows sign-out/shutdown (`SessionEnding`), or a failed start (`ShutdownMode.OnExplicitShutdown`). `OnExit` stops the host as in M5.
- **Single instance:** per data folder (hash of the full path): a named mutex (`Local\`) plus a named auto-reset event. A hidden start (`--minimised`, or started by a toast click) never signals the first instance.
- **Toast activation:** see NOTIFICATION_DESIGN.md. A button pressed while Docket is still starting waits for startup to finish (`MarkReady`).
- **Retry policy for Failed deliveries (decided in M6):** retried once per start of Docket, never within a run. At startup `RecoverAtStartupAsync` deletes `Pending` rows (interrupted), `Failed` rows, and the M5 stand-in's `Skipped` rows (identified by their reason text), so those slots are planned and delivered again. Rationale: a transient failure (for example notifications turned off for a while) is recovered at the next start, while a channel that always fails cannot repeat every minute. A toast that actually showed but whose outcome could not be saved can repeat once after a restart (accepted). **Known limitation:** because Docket is a long-running tray app, a slot that failed (for example Windows notifications were turned off at the notification time) is not retried until the next start of Docket, even if notifications are turned back on an hour later. Accepted for v1 (no attempt counter or timestamp exists on the history row to rate-limit a within-run retry); revisit if it bites.
- **"Start with Windows" on the Settings page** means "a task named Docket exists". The Settings page itself does not check that the task points at this copy of Docket.exe, but since v1.5.7 Docket checks at every start (in the background, `StartupTaskRepairer`): if the task starts a different program, or is missing, while the saved setting is on, it is created again for the running Docket.exe, silently and without administrator rights, and logged (path before and after). A failure is only logged and tried again at the next start. Before v1.5.7 the remedy after moving or reinstalling Docket was to untick it and Save, then tick it and Save again (enabling always replaces the task).

