# Database design

SQLite via EF Core, code-first migrations. Connection string points to `{DataDir}/Database/reminders.db`. On open: `PRAGMA foreign_keys=ON; PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000;`.

## Entities

### PaymentReminder
| Column | Type | Notes |
|---|---|---|
| Id | Guid (TEXT) | PK |
| Subject | TEXT | required, max 998 |
| SenderName, SenderEmail | TEXT | nullable |
| Recipients | TEXT | JSON array (decided M2: EF Core primitive collection) |
| EmailReceivedDate | UTC datetime | nullable |
| EmailBody | TEXT | nullable; plain-text for display/search only; MSG is source of truth |
| OriginalEmailPath | TEXT | relative to data dir; **nullable since recurring reminders** (no email) |
| ContentHash | TEXT | SHA-256 of the MSG, **added** for duplicate detection |
| MessageId | TEXT | Internet Message-ID if present, **added**, secondary duplicate key. Stored normalised (no angle brackets, lower case) |
| SupplierName | TEXT | nullable |
| DueDate | DateOnly | required |
| ReminderDate | DateOnly | resolved reminder date (offsets resolved at save) |
| ReminderPreference | enum/int | **added**: OnDue, 1d, 3d, 7d, Custom, so editing the due date can recompute |
| SnoozedUntil | UTC datetime | **added**, nullable |
| Status | int | stored: Pending, Paid, Cancelled only (Cancelled = "Archived" in the UI) |
| ArchivedDate | UTC datetime | **added**, nullable; set on archive, cleared on restore |
| OverduePromptSnoozedUntil | DateOnly | **added**, nullable; set by "Keep" on the long-overdue prompt |
| Recurrence | int | **added (recurring reminders)**: 0 None, 1 Weekly, 2 Monthly. Default 0 |
| RecurrenceDay | int | nullable; weekday 1 (Mon) to 7 (Sun) when weekly, day of month 1 to 31 when monthly |
| MissedCount | int | occurrences missed since last "Done"; default 0 |
| VatCustomerCode, VatCustomerName, VatPeriod | text | **added (VAT reminders)**, nullable; set only on a VAT reminder (`VatPeriod` is e.g. "202611"). `IsVat` = `VatPeriod` is not null (computed, not stored) |
| VatStatus | int | **added**: 0 Not started, 1 Received, 2 Captured, 3 VAT Captured. Default 0. Forward-only; VAT Captured also archives |
| Notes | TEXT | |
| ImportedDate, CreatedDate, ModifiedDate | UTC | |
| CompletedDate | UTC | set on Paid, cleared on reopen |

Due Today and Overdue are **computed**, never stored (spec 5.5). The stored enum therefore contains only Pending/Paid/Cancelled; the UI-facing `EffectiveStatus` has all five.

Indexes: `(Status, DueDate)`, `(ReminderDate)`, unique `ContentHash`, index on `MessageId`, unique `(VatPeriod, VatCustomerCode)` where `VatPeriod` is not null (one VAT reminder per customer and period). `ApplicationSettings` also has `VatWorkbookPath` (nullable, 1000). See [VAT_REMINDERS_DESIGN.md](VAT_REMINDERS_DESIGN.md).

### RecurrenceOccurrence (table `RecurrenceOccurrences`)
Id, PaymentReminderId (FK, cascade delete), DueDate (DateOnly: the occurrence this row is about), Outcome (0 Done, 1 Missed), RecordedDate (UTC). Index `(PaymentReminderId, DueDate)`. One row is written each time a recurring reminder is marked Done, and one per occurrence that was missed. Never read by the notification engine.

### Attachment
Id, PaymentReminderId (FK, cascade delete), FileName (original), StoredFileName (sanitised, unique per reminder), FilePath (relative), ContentType, FileSize (long), IsInline (**added**), ContentId (**added**, for inline images), CreatedDate. Index on PaymentReminderId.

### NotificationHistory
Id, PaymentReminderId (FK, cascade), NotificationType (Reminder, Overdue, Snoozed...), ScheduledDate (UTC), SentDate (UTC, nullable), Status (Pending, Sent, Failed, Skipped), ErrorMessage. Unique index `(PaymentReminderId, NotificationType, ScheduledDate)` is the duplicate-notification guard.

### ApplicationSettings
Single-row table: NotifyTime (local TimeOnly), LongOverdueDays, DefaultReminderPreference, CheckIntervalSeconds, StartWithWindows, StartMinimised, KeepNoticesOnScreen, BackupRetentionCount. Backups always go to `Backups/` in the data directory. The **data directory path itself** cannot live only in the DB it locates: bootstrap it from `%LocalAppData%\Docket\bootstrap.json`.

## Notes
- Import (M3): `SenderEmail` is stored lower case and `EmailReceivedDate` is truncated to whole seconds, so the subject + sender + received-time duplicate check is an exact match. Duplicate detection runs in this order: identical `ContentHash`, same `MessageId`, same normalised subject (reply/forward prefixes stripped) + `SenderEmail` + `EmailReceivedDate`. `StoredFileName` is unique per reminder case-insensitively. Files live under `Emails/{yyyy}/{MM}/{ReminderId:N}/` (`original.msg`, `attachments/`), created from `Staging/{id:N}/` by a directory rename.
- Paths stored relative to the data directory so the folder can be moved/restored.
- EF Core 8+ maps `DateOnly` natively on SQLite (TEXT). `DateTimeOffset` ordering is poor on SQLite, so UTC `DateTime` is used with a value converter that enforces `Kind=Utc`.
- Migrations applied at startup after a pre-migration backup; failure aborts startup with a clear message rather than running on a half-migrated schema.
- Backups: SQLite online backup (`VACUUM INTO` / backup API), never a raw copy of a WAL database; plus a copy of `Emails/` (M8, see ARCHITECTURE.md).
