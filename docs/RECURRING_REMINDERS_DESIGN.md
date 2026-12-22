# Recurring reminders: design

Requested by the client after the pilot (2026-12-22). A reminder created **by hand** that repeats weekly or monthly, for things that come round again (rent, a weekly task) and have no email. It sits next to the email reminders: same lists, same dashboard, same Windows notices.

## What the user can do
- **+ New recurring reminder** (top right of Due Today, Upcoming, Overdue and All Reminders, and on the Dashboard header, left of the search box; the Dashboard button opens All Reminders with the form). Fields: title, repeats (every week on a weekday, or every month on a day of the month), remind me (on the day, or 1, 3 or 7 days before; weekly cannot use 7), notes, optional files. No drag and drop, no supplier, no due date field.
- Weekly: Monday to Sunday. Monthly: day 1 to 31. **29, 30 and 31 fall on the last day of shorter months** (31st: 28 Feb, 30 Apr, 31 May ...).
- **Done** (replaces "Mark as paid"): finishes this occurrence and moves the reminder to the next one. It is not "Paid" and never appears in the Paid list; the finished occurrence is kept in the detail's History.
- **Stop repeating...** on the detail, after a warning. It archives the reminder (no more notices). From the Archive it can be deleted for good or restored, which starts it repeating again.
- Files can be added when creating and later from the detail ("Add files..."). Stored under `Emails/yyyy/MM/<id>/attachments/`, like email attachments, so backup, restore, delete and the orphan sweep need no special case.
- In lists a recurring reminder has an outlined **↻ Recurring** tag in the first column and "Every Monday" / "Monthly, 22nd" in the Received column.

## Model
One table, no new status. `PaymentReminder` gains `Recurrence` (None/Weekly/Monthly), `RecurrenceDay` and `MissedCount`; `OriginalEmailPath` becomes nullable (`ContentHash` already was; SQLite allows many NULLs in a unique index). A new table `RecurrenceOccurrences` keeps the history. See [DATABASE_DESIGN.md](DATABASE_DESIGN.md). A recurring reminder is always Pending (or Archived); `Status` Paid is never used for it.

`Title` is stored in `Subject`. `SupplierName` is unused.

## Overdue: the rules (decision flagged for the user)
- A missed occurrence stays **Overdue** (red, counted in the sidebar and Overdue list) until marked Done, exactly like an invoice, with **daily overdue notices** (never silenced by the "long overdue" setting).
- **Default for "the next occurrence arrives while the last one is still not done"** (chosen by Claude, easy to change): the missed occurrence is recorded in History as *Missed*, the reminder **rolls to the new due date** (so it shows Due Today/Upcoming again and notifies normally), and the detail shows "Missed N times since it was last marked done". Occurrences never stack: there is only ever one open occurrence. If Docket was closed for several periods, every missed occurrence is recorded and it lands on the current one.
- Alternatives that were not built: keep the old one Overdue and add a second open one (stacking); or never roll until Done (the reminder would stay overdue forever and the schedule would drift). Changing the default is confined to `RecurrenceSchedule.Roll` and `RecurrenceRoller`.

## Where rolling happens
`RecurrenceRoller` (Infrastructure) rolls every pending recurring reminder whose next occurrence has arrived. It runs at the start of each `NotificationEngine` pass (minute timer, wake, start-up), and before `ReminderService` lists, counts, opens or changes reminders. It takes a lock and re-reads the database each time, so two callers cannot record the same miss twice. The pure date rules are in Core (`RecurrenceSchedule`).

## Done, edits and restore
- Done on an occurrence due in the future (done early) moves to the next occurrence after it.
- Editing the title, notes or "remind me" keeps the current due date. Changing the repeat or the day starts a new cycle from today (next matching date; snooze and missed count cleared).
- A one-off reminder cannot become recurring or the other way round.
- Snooze works as for invoices, with one rule: **a snooze never reaches the next occurrence**, so none is skipped. A weekly reminder cannot be snoozed "1 week" (the option is hidden on the detail and the toast); any other choice that would overshoot ends the morning before the next occurrence (`SnoozeCalculator`), and when the next occurrence is tomorrow the snooze is refused. A due-date change by Done or rolling clears a snooze.

## Verification
The user reported on 2026-12-22 that the Windows checklist was run and passed. Earlier, everything WPF (create form, list tag, detail screen, confirmation text, file picker) and the real Windows toast **Done** button had only been compile-checked before that. See [RECURRING_TEST_CHECKLIST.md](RECURRING_TEST_CHECKLIST.md).
