# Notification design

## Toasts for an unpackaged WPF app
Windows toasts require an **AppUserModelID (AUMID)** identity. An unpackaged desktop app gets one by:
1. Setting an explicit AUMID in the process (`SetCurrentProcessExplicitAppUserModelID`), e.g. `Docket.App`.
2. Having a **Start Menu shortcut** with the same AUMID (and, for activation, a registered COM activator CLSID). The installer (or first run) creates `%AppData%\Microsoft\Windows\Start Menu\Programs\Docket.lnk`.
3. Using the Windows notifications library (`Microsoft.Toolkit.Uwp.Notifications` / `CommunityToolkit.WinUI.Notifications`; verify current package) which wires the COM activator for unpackaged apps.

Without the shortcut, toasts silently fail or show under the wrong name. **Dev runs from `dotnet run` need the shortcut created first**; M6 includes a helper for this. MSIX would simplify identity but is not planned (ADR-001).

## Content
Title: supplier (fallback sender). Body: email subject, due date, reminder type ("Due today", "Due in 3 days", "Overdue by 2 days"). Actions: **Open Docket** (foreground activation), **Mark as paid**, **Snooze** (selection: 1 hour / tomorrow / next business day). Attributes limited, no body text or amounts in toasts (privacy on lock screen).

## Activation when the app is not in the foreground or not running
- Running (tray): activation callback → handled in-process (command to repository) without showing the window for Paid/Snooze.
- Not running: the COM activator launches Docket with an activation argument; single-instance logic handles it, performs the action, and exits to tray.
- Failure handling: action errors write `NotificationHistory.Status=Failed` and surface on next window open.

## When to notify
`ReminderBackgroundService` (see ADR-003) evaluates every N seconds (default 60 s):
- reminder is due when `now_local >= ReminderDate + NotifyTime`, status Pending, not snoozed, and no `NotificationHistory` row for `(reminder, type, scheduledDate)`.
- **Missed while off:** on startup and after resume from sleep, the same query finds past-due undelivered items; they are sent once as a single digest toast if more than 3, individually otherwise.
- **Overdue:** one notification when a due date passes, then a daily reminder at NotifyTime (configurable; default on) until Paid/Cancelled.
- **Snooze:** sets `SnoozedUntil`; the service ignores the item until then.
- Windows Focus Assist / Do Not Disturb may suppress toast display; the notification is still recorded as Sent, and the item shows in the dashboard.

## Dedupe and history
Unique key `(PaymentReminderId, NotificationType, ScheduledDate)` (ScheduledDate is the slot's local date for Reminder/Overdue, the snooze end instant for Snoozed; see ADR-003) plus insert-before-send (status Pending → Sent/Failed) makes delivery at-most-once per schedule slot, even across restarts.

## Open questions
- Default notify time (proposal 09:00 local).
- Whether the overdue daily repeat is desired (proposal: yes, toggleable). M5: always on, no setting.
- Decided (user, 2026-12-18): a "due today" notification on the due date, in addition to the reminder-date one and the daily overdue ones. When the reminder date is the due date it fires once (as Reminder). Type `DueToday`.

## Long-overdue behaviour (added 2026-12-17)
Once a Pending reminder is overdue by the configured number of days (default 30), daily overdue toasts stop and the reminder shows an in-app prompt (Mark paid / Archive / Keep). "Keep" sets `OverduePromptSnoozedUntil` to today + N days. Archived reminders never notify.
