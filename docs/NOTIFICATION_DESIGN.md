# Notification design

## Toasts for an unpackaged WPF app
Windows toasts need an **AppUserModelID (AUMID)**. Docket (M6):
1. Sets an explicit AUMID in the process (`SetCurrentProcessExplicitAppUserModelID("Docket.App")`) before any window or toast exists.
2. Uses `CommunityToolkit.WinUI.Notifications` (`ToastNotificationManagerCompat`), which for an unpackaged app writes `HKCU\Software\Classes\AppUserModelId\Docket.App` (display name and icon) and registers a COM activator (`HKCU\Software\Classes\CLSID\{...}\LocalServer32` = `Docket.exe -ToastActivated`) the first time it is used. **No Start Menu shortcut is created**; the earlier design called for one, but the library's registration makes it unnecessary (decided M6; if a Windows version proves otherwise, a shortcut helper is the fallback).
3. Subscribes to `OnActivated` as early as possible in startup, because that is what registers the activator.
The display name comes from the assembly's product name (`Docket`); the library registers the icon. The M8 branding pass gave the exe the Docket icon, but toasts still show Windows' default icon (open item). Native Windows toasts are kept (user decision, 2026-12-18).
Verified on Windows by the user (2026-12-18): toast content, Snooze, Mark as paid, Open Docket, and tray/exit. Not yet tested: a real sign-in start, toasts from the released build, and toasts on the Classic Outlook machine (pilot from 2026-12-19).

## Content
Title: supplier (fallback sender). Body: email subject, due date, reminder type ("Due today", "Due in 3 days", "Overdue by 2 days"). Actions: **Open Docket** (foreground activation; clicking the toast itself does the same; for a toast about one reminder it also opens that reminder's detail from All Reminders (`ReminderOpener`, v1.5.5), after asking first whenever the open page has a reminder or form open, or unsaved settings (it cannot tell an edited screen from one that is only being read), as the import prompt does; the summary toast just brings the window forward), **Mark as paid** (**Done** for a repeating reminder, **Mark as Received** for a VAT reminder, v1.5.5), **Snooze** with a drop-down (tomorrow / 3 days / 1 week, the same choices as in the app; the design's 1 hour and next business day were dropped to match the app). A summary toast (4 or more at once) has only Open Docket. A toast for a reminder replaces an earlier toast for the same reminder (same tag) instead of stacking one per day. Attributes limited, no body text or amounts in toasts (privacy on lock screen).

## Activation when the app is not in the foreground or not running
- Running (tray): activation callback → handled in-process (command to repository) without showing the window for Paid/Snooze.
- Not running: the COM activator launches Docket with an activation argument; single-instance logic handles it, performs the action, and exits to tray.
- Failure handling (changed in M6): a failed Mark as paid / Snooze is logged in full and shown as a small "Docket could not do that. Open Docket to try again." toast (the history row records the delivery of the notification, not what the person did with it). A reminder that is already paid or archived is ignored silently.

## When to notify
`ReminderBackgroundService` (see ADR-003) evaluates every N seconds (default 60 s):
- reminder is due when `now_local >= ReminderDate + NotifyTime`, status Pending, not snoozed, and no `NotificationHistory` row for `(reminder, type, scheduledDate)`.
- **Missed while off:** on startup and after resume from sleep, the same query finds past-due undelivered items; only the latest due slot per reminder is sent, and more than 3 at once become a single digest toast; otherwise they are sent individually. Failed deliveries are retried once per start of Docket (ADR-003).
- **Due today:** one notification on the due date (type `DueToday`; when the reminder date is the due date it fires once, as Reminder).
- **Overdue:** a daily notification at NotifyTime after the due date (always on, no setting) until Paid or Archived, stopping at the long-overdue day count unless "Keep" is active.
- **Snooze:** sets `SnoozedUntil`; the service ignores the item until then.
- Windows Focus Assist / Do Not Disturb may suppress toast display; the notification is still recorded as Sent, and the item shows in the dashboard.

## Dedupe and history
Unique key `(PaymentReminderId, NotificationType, ScheduledDate)` (ScheduledDate is the slot's local date for Reminder/Overdue, the snooze end instant for Snoozed; see ADR-003) plus insert-before-send (status Pending → Sent/Failed) makes delivery at-most-once per schedule slot, even across restarts.

## Open questions
- Decided: the default notify time is set in Settings; the daily overdue repeat is always on (no setting).
- Decided (user, 2026-12-18): a "due today" notification on the due date, in addition to the reminder-date one and the daily overdue ones. When the reminder date is the due date it fires once (as Reminder). Type `DueToday`.

## VAT reminders (added 2026-12-26)
A VAT reminder is an ordinary Pending reminder with the same slots (reminder date, due today, daily overdue). Differences: (1) `NotificationPlanner.LatestDue` returns null once `VatStatus` is past Not started (Received, Captured, VAT Captured), so nothing more is sent, also for a slot that was missed meanwhile; (2) the toast title is "VAT reminder" and there is no Mark as paid button (Snooze, Open Docket); (3) it is exempt from the long-overdue cut-off, so daily overdue notices continue until a VAT status is set or it is archived. See [VAT_REMINDERS_DESIGN.md](VAT_REMINDERS_DESIGN.md).

## Recurring reminders (added 2026-12-22)
A recurring reminder is an ordinary Pending reminder whose `DueDate` moves on, so the planner and the history keys (`ScheduledDate` = reminder date, or the day for overdue notices) work unchanged: each occurrence gets its own slots. Differences: (1) the toast title is "Recurring reminder" and the second button reads **Done** (same action key as "Mark as paid"; `ReminderService.MarkPaidAsync` marks a recurring reminder done); (2) it is **never long overdue**: the daily overdue notices continue until the next occurrence replaces it (`NotificationPlanner.OverdueSlotAllowed`, `ReminderRules.IsLongOverdue`); (3) `RecurrenceRoller` runs at the start of every engine pass (and before the app reads lists) so a missed occurrence is recorded and the new due date is in place before slots are planned. See [RECURRING_REMINDERS_DESIGN.md](RECURRING_REMINDERS_DESIGN.md).

## Long-overdue behaviour (added 2026-12-17)
Once a Pending reminder is overdue by the configured number of days (default 30), daily overdue toasts stop and the reminder shows an in-app prompt (Mark paid / Archive / Keep). "Keep" sets `OverduePromptSnoozedUntil` to today + N days. Archived reminders never notify.
