# M4 manual test checklist (Windows, Classic Outlook)

**Result (2026-12-18): verified by the user on Classic Outlook. The Import email menu entry was removed in M7.**

Run on a machine with Classic Outlook, non-elevated. Use test emails only. Tick each row or note what happened.

| # | Steps | Expected |
|---|---|---|
| 1 | Start Docket. Open Import email, drag one email from Classic Outlook. | The email appears under "From the email" (subject, sender, received, attachments) and a "Your reminder" form below. Supplier is filled with the sender's name. |
| 2 | Click Save reminder without a due date. | A message asks for the due date; nothing is saved. |
| 3 | Pick a due date 10 days ahead, "Seven days before". | The preview says the reminder date is 3 days ahead. Save reminder. The card turns to "Registered". |
| 4 | Open Upcoming. | The reminder is listed with supplier, subject, received, due date, "Seven days before" and an Upcoming pill. No amounts or invoice numbers anywhere. |
| 5 | Drag the same email again. | It is reported as already registered; no form. |
| 6 | Drag 2 different emails at once. | The form appears for the first; after Save or Skip the second one follows. Skip leaves nothing saved. |
| 6b | While one is still waiting, drag another email in. | The waiting one stays; the new one is queued behind it. Nothing is lost. |
| 7 | Choose "Custom date" and a date after the due date. | An error says the reminder date cannot be after the due date. |
| 8 | Register one with a due date of today and one with a past due date. | They appear in Due Today and Overdue. A due date today with "Seven days before" gets a reminder date of today. |
| 9 | Double-click a row (or select it and press Open). | The detail screen opens. Change supplier, due date and notes, Save changes. Go back: the list shows the new values. |
| 10 | In the detail, Snooze until tomorrow. | "Snoozed until <tomorrow> at your reminder time" shows. Remove snooze clears it. |
| 11 | Mark as paid. | Back on the list with "Marked as paid." The reminder is in Paid and All Reminders, not in Upcoming. |
| 12 | Open it in Paid, Reopen. | Back in an open list, no completion date. |
| 13 | Select two rows (Ctrl+click), Archive selected. | Both leave the list and appear in Archive. |
| 14 | In Archive open one, Restore. | It returns to its previous list. An archived paid reminder returns as paid. |
| 15 | In Archive open one, Delete permanently, answer No, then Yes. | No: nothing happens. Yes: gone from Archive. The folder under Emails\ in the data folder is removed. The email in Outlook is untouched. |
| 16 | Set Settings > long-overdue days to 1, register a reminder due 3 days ago, open it. | A banner asks "Do you still need to pay it?" with Mark paid, Archive and Keep. Keep hides the banner. |
| 17 | Look at the log in the data folder's Logs folder. | Entries for each action with reminder id, subject and sender. No email body text. |
| 18 | Check the screens at 100% and 150% display scaling. | Nothing is cut off; the date pickers, combo box and table are readable. |
