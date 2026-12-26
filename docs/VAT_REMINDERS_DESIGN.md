# VAT reminders: design (Phase 3, v1.5.0)

Requested by the client on 2026-12-26. Each VAT period the client has an Excel workbook that lists the customers who must pay VAT. Docket reads that list and creates one reminder per customer, so the client can follow each customer from "Received" to "VAT Captured". Agreed with the user in the planning thread; the answers are recorded here.

## What the user can do
0. **Dashboard:** an *Import VAT customers* button (header, left of New recurring reminder) runs the same import with the saved workbook path. With no workbook chosen, the review screen says "Choose the VAT workbook in Settings first." and *Back to Settings* leads there.
1. **Settings > VAT workbook card:** *Browse...* saves the path to the workbook at once (it takes no part in the Save bar). *Import VAT customers* opens the review screen.
2. **Import:** Docket copies the workbook into `<data folder>\Vat\vat-workbook.xlsm` (or `.xlsx`) and reads **only the copy**. The original is opened read-only with sharing allowed, so it can be open in Excel; it is never written, and macros are never run. One copy is kept; each import replaces it through a temporary file, so a failed copy never destroys a good one. The copy is not part of backups (it can be re-imported at any time; `Vat` survives a restore because a restore replaces only the database and `Emails`).
3. **Review screen** ("VAT period 202611"): the customers that still need a reminder, as "(A101) Arterial Enterprises (Pty) Ltd". The user can *Remove* any row, type a **due date per row** or choose one date and *Apply to all*, choose *Remind me* (on the due date, or 1, 3 or 7 days before; no custom date because one choice covers the batch), then *Create reminders*. A row without a due date blocks the create with a message naming it.
4. **Re-import** (same period, new customers picked up): a customer that already has a VAT reminder for the same **customer code + period** (archived ones included, code compared ignoring case) is skipped; only new customers are shown, and the screen says how many were skipped. Reminders from earlier periods are never touched.
5. **In the app:** the reminder shows its title (for example "(A101) Arterial Enterprises (Pty) Ltd") in the **Supplier** column and an outlined **VAT** tag (like Recurring) in the **Subject / title** column, in the lists and on the dashboard (v1.5.1; recurring reminders the same); the detail has the tag beside the status. The list column "Received / repeats" shows the period ("202611"); the VAT status is the coloured pill beside the tag (v1.5.3). A **VAT only** tick box above every list filters to them. The detail shows the period and the VAT status, the normal Your reminder form (due date, remind me, notes; no supplier box) and the status button.

## VAT status (separate from the payment status)
`Not started` (initial) then **Received**, **Captured**, **VAT Captured**: the three actions the user triggers, one button each on the detail, **only the next one is offered** (no skipping, no stepping back; enforced in `ReminderTransitions.AdvanceVat` as well).
- Received or Captured: the reminder stays open (still in its list, still Due Today / Overdue by date) but **sends no more notices** (`NotificationPlanner.LatestDue` returns null for a VAT reminder past Not started). A snooze is cleared.
- **VAT Captured** (after a confirmation, because it cannot be undone): the reminder is **archived at once** with the status kept. Restoring it from the Archive brings it back as pending, still VAT Captured and silent; deleting from the Archive works as for any reminder.
- A VAT reminder is never "Paid": *Mark as paid* is not offered, the service refuses it, and the toast has no Mark as paid button. Its buttons (v1.5.5) are Snooze, **Mark as Received** (sets the first status without opening the window, which also stops the notices) and Open Docket (opens that reminder). Title "VAT reminder". A stale toast is harmless: Mark as Received only works from Not started, and Snooze is refused once a status is set (`ReminderTransitions.Snooze`), so no snooze is left on a reminder whose notices have stopped.

## Notices
Same schedule as other reminders: the reminder date (normal preference), then a due-today notice, then daily overdue notices. **Default chosen (flag for review):** a VAT reminder is exempt from the long-overdue cut-off (like recurring ones): overdue notices continue daily until a VAT status is set or the reminder is archived, and the "Still need to pay this?" prompt never shows for it.

## Workbook format (verified against the client's sample, which is read-only and never committed)
- Sheets are matched by name ignoring case: `control` and `schedule`.
- `control!C6` = VAT period (text or number, e.g. 202611; compared as trimmed text). `control!C7` (the date the VAT is due at SARS) is **not used**.
- `schedule`: header on row 16, data from row 17. **B** = customer code, **C** = customer name, **D** = period (text). Column **F** (amount) is never read, stored or shown. Rows where D equals the period are imported; blank rows and other periods are skipped. A matching row with an empty code or name, or a code already listed, is left out and counted ("N row(s) ... were left out").
- Clear messages for: no path chosen, wrong file type, file not found / folder unavailable / cannot be copied, not a readable workbook, missing `control` or `schedule`, empty period, and no customers for the period.
- Reading uses **DocumentFormat.OpenXml 3.5.1** (MIT, Microsoft, maintained). It only parses the package, so macros in an `.xlsm` never run, and it needs no Excel. It adds about 6 MB to the self-contained exe. Alternative considered: ClosedXML (also MIT) pulls in more packages for features Docket does not need.

## Model
`PaymentReminder` gains `VatCustomerCode`, `VatCustomerName`, `VatPeriod` (all null for other reminders; `IsVat` = `VatPeriod != null`, computed) and `VatStatus` (int, default 0). `OriginalEmailPath` stays null, as for recurring reminders; the title is stored in `Subject` and `SupplierName` is unused. A partial unique index on `(VatPeriod, VatCustomerCode)` (where `VatPeriod` is not null) guarantees one reminder per customer and period. `AppSettings` gains `VatWorkbookPath`, written only by `SetVatWorkbookPathAsync` (a Save of the other settings keeps the stored value). Migration `AddVatReminders`.

## Code map
Core: `Entities/VatStatus`, `Vat/*` (`IVatService`, `IVatWorkbookReader`, `VatCustomer`, `VatImportPreview`, `VatTitle`, ...), `Reminders/VatReminderInput`, `ReminderTransitions.CreateVat/AdvanceVat`, `ReminderValidator.ValidateVat`, `NotificationPlanner`. Infrastructure: `Vat/VatWorkbookReader`, `Vat/VatService`, `ReminderService.SetVatStatusAsync`. Desktop: `VatWorkbookSettingsViewModel` (Settings card), `VatImportViewModel` + `VatImportView` (review screen, a page without a menu entry), list filter, detail buttons.

## Logging and privacy
Logs the period, counts, customer codes and names, ids and full exceptions. No amounts exist in the app (never read). Customer names appear in the UI and in notices as part of the title, like a supplier name for email reminders.

## Verification
Automated: unit tests for the rules and planner, integration tests with a small generated `.xlsm` fixture (never the real file): reader cases, copy, locked original, re-import skipping, status sequence, archive, persistence. The sample workbook was also read once through the reader on the build machine (period and customer count only) to check the real layout. **Not verified on Windows:** all WPF screens (compile-checked only), the Browse dialog, a workbook open in Excel, toasts without the Mark as paid button. See [VAT_TEST_CHECKLIST.md](VAT_TEST_CHECKLIST.md).
