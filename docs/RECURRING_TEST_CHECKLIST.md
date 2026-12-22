# Recurring reminders: Windows test checklist

**Status: run on Windows and passed (user, 2026-12-22).** Recorded on the user's word; the steps are kept for later regression runs.

Run on the PC with a build of this branch. Use fake titles. Tick each line; write down anything odd.

## Create
1. Open **All Reminders**. A **+ New recurring reminder** button is at the top right. It is also on Due Today, Upcoming and Overdue, but not on Paid or Archive.
2. The **Dashboard** also has **+ New recurring reminder**, in the header, just left of the search box. It opens All Reminders with the same form. Choose either button. The form shows Title, Repeats, On day, Remind me, Notes, Files. There is no supplier or due date.
3. Choose **Every month**, day **22nd**. The preview says "Next due ..." and when you will be reminded.
4. Choose **Every week**: the day list becomes Monday to Sunday. Choose Friday; the preview changes.
5. Save with an empty title: an error appears. Enter a title and save: you return to the list and the reminder is there.
6. Create another with **Add files...**, choose a PDF and an Excel file; both names show; save.
7. Create a monthly reminder on the **31st**. In a month with fewer days (check the preview after setting your PC date, or just read the note on the 31st option) it should say last day in shorter months.

## Look
8. The new reminders have the outlined **↻ Recurring** tag where the supplier would be, and "Every Friday" / "Monthly, 22nd" in the Received / repeats column. Email reminders look as before.
9. On the **Dashboard**, a recurring reminder due soon shows in the table with the tag text and in the calendar.
10. Open one (double-click). You see Recurring tag, status, "Every month on the 22nd", Files, YOUR REMINDER form, Actions. There is no "From the email" box, no Open email button, no Mark as paid, no Archive. The buttons are **Done**, Snooze ..., **Stop repeating...**.
11. On the one with files, **Open** opens the PDF. **Add files...** adds another.

## Done
12. On a reminder due today press **Done**. You go back to the list with "Done. It comes back on ...". It is now in Upcoming with the next date, not in Paid.
13. Open it again: History shows the date as **Done**.

## Overdue (the important part)
14. Create a weekly reminder for a day that has passed this week by changing your Windows date back one day, or edit the database (ask me for a script). Alternatively create a reminder for today and wait until tomorrow.
15. The day after its due date without pressing Done: it shows **Overdue** (red), the sidebar Overdue count includes it, and a Windows notice "Recurring reminder ... Overdue by 1 day" appears at the notice time.
16. The next day the overdue notice repeats (daily), like an invoice.
17. When the **next occurrence date arrives** (a week later for weekly, the next 22nd for monthly) and it was never marked Done: open it. History has the old date as **Missed**, the due date is the new one, the page says "Missed 1 time since it was last marked done", and a normal notice appears for the new date.
18. Press Done: the missed note disappears.

## Notices
19. A due recurring reminder's Windows notice has the title **Recurring reminder**, the reminder title below, and buttons **Snooze**, **Done**, **Open Docket**.
20. Press **Done** on the notice with Docket closed to the tray. Reopen Docket: the reminder moved to its next date.

## Snooze
- On a **weekly** reminder the detail has "Snooze until tomorrow" and "Snooze 3 days" but **no** "Snooze 1 week", and the notice's snooze list has the same two choices.
- On a **monthly** reminder all three choices exist. Snooze 1 week on one due in 3 days: the detail says it is snoozed until the morning before its next occurrence at the latest, never past it.
- Snoozing a reminder whose next occurrence is tomorrow gives a message instead of snoozing.

## Stop repeating, restore, delete
21. On the detail press **Stop repeating...**. A warning appears saying it moves to the Archive. Choose Cancel: nothing changes. Choose it again and confirm: it is gone from the lists and in **Archive**.
22. Open it in the Archive. **Restore** brings it back repeating. **Delete permanently** removes it and its files after a warning.

## Upgrade and backup
23. Start the new build on a copy of real data: existing invoice reminders look and behave as before (log has no errors). A backup `pre-migration-...db` is made.
24. Back up now, create a recurring reminder with a file, restore the older backup, and check nothing breaks.
