# VAT reminders: Windows test checklist

**Status: not yet run on Windows.** The screens were only compile-checked. Use a COPY of the real workbook or a made-up one, and fake data where you can.

## Settings and import
1. Settings has a **VAT workbook** card (left column, under Starting Docket). It says "No workbook chosen yet." *Import VAT customers* is greyed out.
2. *Browse...*: pick the workbook (.xlsm). The path shows, "Saved..." appears, *Import* is now enabled. Leave Settings and come back: the path is still there. Change another setting and Save: the path is unchanged.
3. Open the workbook in Excel and leave it open. Choose *Import VAT customers*: the review screen opens (no "file in use" error). Check the original file's modified time did not change.
4. `<data folder>\Vat\` contains `vat-workbook.xlsm` (a copy).
5. The review screen shows "VAT period <the period in control!C6>" and "(code) name" rows. Compare the count with the workbook (rows of that period in schedule, from row 17). No amounts anywhere.

5a. The **Dashboard** header has **Import VAT customers**. With no workbook chosen (try it before step 2, or clear the path) it opens a screen saying "Choose the VAT workbook in Settings first." and *Back to Settings* goes to Settings. With a workbook chosen it opens the same review screen as step 3.

## v1.5.1 polish
a. In every list and on the dashboard table, a VAT or Recurring reminder shows its title under **Supplier** and the **VAT** / **↻ Recurring** tag under **Subject / title** (Email subject on the dashboard). Email reminders look as before.
b. On a reminder detail the Snooze buttons are smaller and sit in their own **SNOOZE** row below the main buttons (Mark as Received, Archive, ...). The row is gone once a VAT status is set.
c. The dashboard table lists **all** open reminders (overdue first, then by due date) and scrolls inside its card when long. Above it are **VAT**, **Recurring**, **Standard** buttons: clicking one fills it and filters; clicking another switches (only one is ever filled); clicking the filled one again clears it. Standard = neither VAT nor recurring. Search and clicking a calendar day still narrow the table.
d. Choose a filter, open another page (e.g. Upcoming) and come back: the filter is still selected. (It is forgotten when Docket restarts.)

## v1.5.2 dashboard status button
e. On the dashboard table, every **VAT** row has a button beside the due date; Recurring and Standard rows have none. A new row says **Mark as Received**. Click it: the button becomes **Mark as Captured** (the row stays, in the same place, and the active filter and scroll position are kept), notices for it stop. Click again: **Mark as VAT Captured**.
f. Click **Mark as VAT Captured**: the same confirmation as on the detail appears. Choose No: nothing changes. Choose Yes: the row leaves the dashboard and the reminder is in the Archive. The detail screen buttons still work as before (and show the same status).

## v1.5.3 status colours
g. Beside the **VAT** tag, every VAT row (dashboard, All Reminders / Upcoming / Due Today / Overdue / Archive, and the reminder detail) shows a coloured status pill: **Not started** grey, **Received** blue, **Captured** violet, **VAT Captured** (archived) grey like Not started, by design since the reminder has left the list. No green, amber or red is used for them (those stay for Upcoming, Due today, Overdue). Click "Mark as Received" on a row: its pill turns blue; "Mark as Captured": violet.
h. The dashboard button is a neutral grey outline (not teal) and "Mark as VAT Captured" shows in full, not cut off, also on a narrow window (1280 wide). Check the pills read clearly on a selected row.

## Create
6. Choose *Create reminders* with no dates: the message names the first customer without a date. Nothing is created.
7. Pick a date, *Apply to all*: every row gets it. Change one row's date. *Remove* two rows. Choose Remind me "One day before". *Create reminders*: "N VAT reminders created."
8. *Show reminders*: All Reminders lists them with a **VAT** tag, the title "(A101) Name", "202611" (the period) in the Received column, the due dates you chose. Tick **VAT only**: only they remain. The Dashboard shows them too.
9. Open one: VAT tag, "Period 202611", "VAT status: Not started", notes box works (save), no supplier box, no From the email box, **no Mark as paid**, button **Mark as Received**.

## Re-import
10. Import again, same workbook: "Every customer for this period already has a reminder." and no rows. Archive one VAT reminder and import again: still skipped.
11. Add a new customer row (same period) to a COPY of the workbook, point Settings at it, import: only the new customer is listed, "N already have one and were skipped".
12. Change control!C6 on a copy to a period with no rows: a clear message with the period. Point Settings at a file without the `schedule` sheet: a clear message.

## Statuses
13. On one reminder press **Mark as Received**: the status line shows Received, only **Mark as Captured** is offered, it stays in its list.
14. **Mark as Captured**, then **Mark as VAT Captured...**: a confirmation appears; choose it: you are back at the list with "VAT Captured. The reminder is in the Archive." and it is in the Archive (restore keeps it VAT Captured; delete works).
14a. The VAT Captured confirmation reads "...Choose Yes to mark it VAT Captured."
14b. After Mark as Received the detail no longer says "You will be reminded on ..." and offers no Snooze buttons.
15. Statuses never offer a step back or a skip.

## Notices
16. A VAT reminder that is not started and due today or overdue produces a toast titled **VAT reminder** with **Snooze**, **Mark as Received** and **Open Docket** (no Mark as paid).
17. After Mark as Received, no further toast arrives for that reminder (also not overdue ones the next day). Other reminders still notify.
17a. (v1.5.5) Press **Mark as Received** on the toast: no window opens, and the reminder shows Received (blue pill; dashboard and lists update, the dashboard button now says Mark as Captured). No more toasts for it.
17b. Click the toast body or **Open Docket** on a single-reminder toast: Docket comes forward showing that reminder's detail. With another reminder's detail or a form already open, Docket asks first (title "Open reminder": it will leave the open screen and anything not saved there is lost; it cannot tell an edited screen from one you are only reading). Cancel keeps what you had, "Open the reminder" switches to the notice's reminder. A reminder that no longer exists shows "That reminder no longer exists." and keeps your open screen. Clicking the toast of the reminder that is already open does nothing. On the summary toast (4+ at once), Open Docket only brings the window forward. Try it with Docket closed to the tray too.
17c. Stale toast: leave a VAT toast in the Action Center, set the reminder to Received in Docket, then press Snooze or Mark as Received on the old toast: nothing changes and no "snoozed until" text appears on the detail. Same for an archived reminder.
