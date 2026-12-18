# M3 manual test checklist (needs Classic Outlook)

**Historical (M3; reminders are saved since M4). Result (2026-12-18): normal email drags verified on Classic Outlook; attachment drag, Explorer file and 25 MB+ email rows not run.**

Run `Run-Docket.cmd` (not elevated), open **Import email**, and drag emails from Classic Outlook onto the drop zone. Nothing is saved in M3; the page only shows what was read. Tick each line and note anything odd.

| # | Test | Expected |
|---|---|---|
| 1 | Drag one ordinary email | Subject, sender, received time right; "Ready to register". Log shows the descriptor flags, size, medium and "compound file header True" for it (this is what the M3 follow-up fixed: all emails had been rejected) |
| 2 | Drag an email with no attachments | "No attachments." |
| 3 | Drag an email with 2+ attachments (PDF, image) | All attachment names listed |
| 4 | Drag an email with an inline image (logo in the signature) | Image listed with "(inline)" |
| 5 | Drag 3 emails at once | 3 entries, "3 of 3 emails read." |
| 6 | Drag the same email again, **after Clear** | Still "Ready" (nothing is saved in M3, so nothing to duplicate) |
| 7 | Drag the same email twice in one drop (for example a sent copy and its received copy, if you have both) | Second shows as already registered or is ready; note which |
| 8 | Drag an attachment out of an email | PDF or image: message "That does not look like an Outlook email (it may be an attachment)". A .msg attachment is accepted (it is a real message). An old .doc or .xls fails as "unreadable" (known, see ADR-002) |
| 9 | Drag a file from File Explorer | Message: "This is not an email from Classic Outlook" |
| 10 | Drag from New Outlook (if you can switch) | Message about Classic Outlook, no crash |
| 11 | Drag an email of 25 MB or more | Reads; note how long the window freezes |
| 12 | Drag an email with an attached .msg or .eml | Attached message listed |
| 13 | Click **Clear**, close and reopen Docket | The `Staging` folder inside the data folder (shown on the Settings page) is empty (startup cleans it) |
| 14 | Open the newest file in the data folder's `Logs` folder | Lines show ids, subject, sender, Message-ID, sizes and counts (enough to trace an email), and full exceptions if something failed. No email body text, and no recipient list |

What I could not test without Outlook: all of the above against real mail. Fixture-based automated tests cover parsing, attachment names, duplicates, commit and rollback.
