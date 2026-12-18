# Development roadmap

Status legend: **Not started** · **In progress** · **Completed** · **Blocked**
Rule: no milestone starts without the user's approval of the previous one.

| # | Milestone | Status | Exit criteria |
|---|---|---|---|
| 0 | Planning and documentation | Completed | docs reviewed; open decisions answered |
| 1 | Outlook drag-and-drop proof of concept | Completed (2026-12-17, approved by user; GO, see M1_FINDINGS.md. Open items carried to M3: large-email test, fixed-build re-run skipped by user) | all 7 PoC tests pass on user's Classic Outlook; findings documented |
| 2 | Application foundation | Completed (approved by user 2026-12-17) | solution builds; DI, MVVM, SQLite, migrations, logging, settings, shell + navigation |
| 3 | Email import and storage | Completed (2026-12-18; verified by the user on Classic Outlook, PR 9/10. Not run: attachment drag, Explorer file and 25 MB+ email rows of M3_TEST_CHECKLIST.md) | validated import; MSG + attachments stored; duplicates detected; errors reported |
| 4 | Reminder management | Completed (2026-12-18; PR 11 and list restyle PR 12; verified by the user on Classic Outlook, see M4_TEST_CHECKLIST.md) | register/edit/paid/reopen/snooze/archive with Core unit tests |
| 5 | Background reminder engine | Next (start only on the user's go-ahead) | scheduling, overdue, missed recovery, history, no duplicate notifications (clock-driven tests) |
| 6 | Toasts, tray and startup | Not started | toast actions, tray, Task Scheduler startup, graceful exit |
| 7 | Dashboard and refinement | Not started | all views, search/filter/sort, open email/attachments; dashboard per `mockups/mint-dashboard.png` (stat tiles, drop zone, upcoming table, calendar, recent activity, initials badge from the Windows profile); remove the temporary Import email menu entry |
| 8 | Testing and release | Not started | test suites, backup/recovery tests, self-contained publish (must run with no .NET installed), install docs |

## Milestone details

### M0 — Planning (this)
Deliverables: CLAUDE.md, README, all docs, ADR-001..003, repo skeleton commit (docs only). Open decisions in ARCHITECTURE.md §10 resolved.

### M1 — Outlook PoC (highest risk, done first)
Throwaway WPF app in `poc/`. Inspect formats, read descriptors, fetch `FileContents` per index (IStorage/IStream), save MSG, parse with MsgReader, show subject/sender, extract attachments; test matrix in OUTLOOK_INTEGRATION.md. Output: findings document and go/no-go on OLE approach vs Outlook COM fallback (ADR-002 update). Needs the user for manual tests with real Outlook.

### M2 — Foundation (completed; user tested on Windows 2026-12-17; Mint restyle and new menu built, awaiting the user's approval of the restyled look)
Delivered: solution and five projects (net10.0 / net10.0-windows10.0.19041.0), Core entities and settings rules, EF Core SQLite context with `InitialCreate` migration, pre-migration backup, WAL and foreign keys, bootstrap file and data-directory layout, settings service, Serilog file logging, MSG code-page registration, plain DI composition root, MVVM base, navigation, colour/typography/control dictionaries (restyled to the Mint design on 2026-12-17), shell and a real Settings page. Automated tests: 76 unit and 68 integration at the time of the restyle, all passing. See `docs/M2_TEST_CHECKLIST.md` for the manual Windows checks. Restyle to the Mint design (2026-12-17): new Colors, Typography, Controls, `Themes/Icons.xaml`, nav icons (`PageCatalog.IconKeyOf`, `ResourceKeyToGeometryConverter`), `LedgerTextBox` renamed `FieldTextBox`, and a menu in the mockup order (Dashboard, Due Today, Upcoming, Overdue, All Reminders, Paid, Archive, Import email, Settings). It compiles and the tests pass; the dev PC screenshots looked right, but the user has not yet approved the restyled look or the new menu. Deferred: generic host (added with the background service in M5), high-contrast fallback, DatePicker and timeline styles (M4/M7).

Original scope:
Create the real solution, DI/host, MVVM base, EF Core + initial migration, settings service, logging, data-directory bootstrap, shell with sidebar navigation, theme dictionaries. Unit/integration test projects wired.

### M3 — Import and storage
Productionise M1 code behind `IEmailImportService`; staging then atomic move; transactions; duplicate detection; error taxonomy and UI messages; integration tests with sample MSG fixtures (non-sensitive, generated).

### M3 — status
Built: Core import contracts (`IEmailImportService`, results, errors, duplicate keys, file-name sanitiser), Infrastructure OLE drop reader (production version of the M1 code), MsgReader parsing with attachment extraction, staging and atomic move, duplicate detection, single-transaction commit with rollback of the file move, startup staging cleanup, and an "Import email" page with a drop zone that shows what was read (nothing is saved until M4's registration screen calls `CommitAsync`). Tests: 66 unit, 60 integration (fixtures generated with MsgKit). Not verified: anything that needs real Classic Outlook or a Windows display.

### M4 — Reminder management
Registration screen, preferences → `ReminderDate`, edit, status transitions, snooze, cancel. Core rules fully unit tested.

### M4 — status
Built: Core rules (`Docket.Core/Reminders`: computed `EffectiveStatus`, reminder-date resolution, validation, the status transitions, snooze calculator), `ReminderService` (queries per view, edit, mark paid, reopen, snooze, keep, archive/restore, permanent delete of record and stored files), the registration form on the Import page (one email at a time; Save calls `CommitAsync`, Skip discards the staged copy; a new drop queues behind emails still waiting instead of replacing them), and real Due Today / Upcoming / Overdue / All Reminders / Paid / Archive lists with a detail screen (edit, actions, long-overdue banner), multi-select bulk archive and a confirmed delete from the Archive.
Decisions: offsets that would fall before today become today; a custom date must be on or before the due date; All Reminders = pending + paid; restoring an archived reminder returns it to paid if it had a completion date, otherwise pending (no new column); changing the due date clears the snooze and the "Keep" postponement; snooze choices are tomorrow / 3 days / 1 week at the notification time (stored only; M5 acts on it).
UI revision (PR 12): the lists are card-style tables with a status-coloured row bar (Due Today uses #E8912D) and the sidebar shows count badges for Due Today, Upcoming and Overdue.
Not in M4 (M7): search, filter, sort, dashboard tiles/calendar, opening the email or attachments, the "paid older than 90 days" archive view.
Startup also moves stored email folders that no reminder owns (older than 1 hour) into an `Orphaned` folder in the data directory instead of deleting them (`QuarantineOrphanedFoldersAsync`); a failure there never blocks startup. View models pass an application-shutdown cancellation token. Registering an email that turns out to be a duplicate (the same email queued twice) marks it as a duplicate and moves on.
Tests: 148 unit, 97 integration. Not verified: the WPF screens on a Windows display (compile-checked only) and anything that needs Classic Outlook.
UI follow-up (2026-12-18): reminder lists restyled as card tables and count pills added to the menu (see `UI_DESIGN_GUIDELINES.md`). Checked on screen on the dev PC with sample data; 148 unit and 100 integration tests pass.

### M5 — Background engine (completed; see status below)
Original scope: `ReminderBackgroundService` with injected clock; history; missed-reminder recovery; resume-from-sleep handling.

### M5 — status
Built: `NotificationPlanner` (Core; pure rules for which slot is due: reminder date, daily overdue, snooze ended), `NotificationEngine` (one evaluation pass: reads the database, records a `NotificationHistory` row before delivering, delivers, records the outcome; deletes rows left Pending by a crash at startup so the slot is delivered again), `ReminderBackgroundService` (hosted loop: startup, every `CheckIntervalSeconds`, and immediately on a wake signal), `IWakeSignal` with a Windows implementation (resume from sleep, clock / time-zone change; Desktop), `INotificationSink` with a logging stand-in that records Skipped until M6, and the generic host in `App.xaml.cs`.
Decisions: only the latest due slot per reminder is considered, so a long absence gives one notification; the duplicate-guard key is the local date of the slot (not the time), so changing the notification time never resends (a time-zone change only if it keeps the local date); more than 3 due in one pass are one digest; daily overdue notifications stop at the long-overdue day count and resume while "Keep" is active; an overdue slot older than yesterday is never sent late; the daily-overdue on/off setting from the design is not added (always on); a "due today" notification (type `DueToday`) fires on the due date when it differs from the reminder date (user decision). A failed delivery is not retried (at most once).
Tests: 172 unit, 120 integration (planner rules, DST, engine against real SQLite with a fixed clock, restart, failure, cancellation, log contents, the hosted loop and wake signals). Not verified: the Windows wake events, host start and shutdown in the real app, and the log output on a real run (see `docs/M5_TEST_CHECKLIST.md`).

### M6 — Notifications and startup
Carry-overs from M5: delete the `Skipped` history rows written by the stand-in sink when the toast sink is installed, and decide whether `Failed` deliveries are retried.
AUMID/shortcut, toasts and actions, activation when not running, tray, single instance, Task Scheduler registration, start minimised.

### M7 — Dashboard
Summary cards, lists, search/filter/sort, open email (shell open of MSG) and attachments (with executable warning).

### M8 — Release
Edge-case and recovery tests, backup/restore, self-contained win-x64 publish, installer or zip, install and config docs.
**Release requirement (user, 2026-12-17):** the shipped product must run on a machine with no .NET installed (self-contained publish). Exit check: install and run it on a clean Windows machine/VM without any .NET runtime or SDK, including startup task and toasts.

## Risk register
| # | Risk | Likelihood | Impact | Plan |
|---|---|---|---|---|
| R1 | Outlook `FileContents` as IStorage not handled by WPF; produced MSG incomplete | High | High | M1 first; COM `SaveAs` fallback |
| R2 | MSG parsing gaps (inline images, nested mails, encrypted) | Medium | Medium | MsgReader eval; always keep original.msg |
| R3 | Toast identity/activation for unpackaged app, esp. action buttons when app not running | High | Medium | AUMID shortcut + COM activator; test early in M6; spike possible earlier |
| R4 | .NET 8 out of support (since Nov 2026) | Certain | Medium | Resolved: targeting .NET 10 (user approved) |
| R5 | UIPI / elevation mismatch blocks drop | Medium | Medium | never elevate; detect and message |
| R6 | Missed notifications after sleep/off, DST, time zone change | Medium | High | clock abstraction, recovery query, tests |
| R7 | SQLite WAL backup/corruption, data dir moved | Low | High | online backup API, relative paths, pre-migration backup |
| R8 | Large emails (100 MB+) block UI or exhaust memory | Medium | Medium | stream copies, progress, cancellation |
| R9 | Cannot test Outlook automatically | Certain | Medium | interface seams, fixture MSGs, manual checklist |
| R10 | Sensitive data leaking to logs/toasts | Low | High | logging rules in CLAUDE.md, review in M8 |

## Later to-dos
- App icon and logo: official assets supplied 2026-12-18; apply in the final look-and-feel pass, following `docs/BRANDING_GUIDELINES.md`.
