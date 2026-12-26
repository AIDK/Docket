# Docket

Docket is a local Windows desktop app that turns emails in Classic Outlook into payment reminders. Drag an invoice email in, set a due date, and Docket keeps the original email and attachments on your machine and reminds you when payment is due. Nothing leaves your computer, and Outlook is not needed after the import.

## Status
All milestones M0 to M8 and both Phase 2 items are built and merged to `main`. **Version 1.1.0 is with the client pilot** (last updated 2026-12-19).

| Milestone | State |
|---|---|
| M0 Planning and documentation | Done |
| M1 Outlook drag-and-drop proof of concept | Done (go) |
| M2 Application foundation (shell, settings, database, logging) | Done |
| M3 Email import and storage | Done; verified on Classic Outlook for normal email drags |
| M4 Reminder management | Done; verified on Classic Outlook |
| M5 Background engine | Done; sleep/wake, due-today and digest checks not run on Windows (automated tests only) |
| M6 Notifications and startup | Done; toasts, buttons, tray, Settings checkboxes and footer verified on Windows. A real sign-in start (reboot) is not yet tested |
| M7 Dashboard | Done; verified on the Classic Outlook machine (register, edit, open attachments and email, due dates, past-due shows overdue) |
| M8 Testing and release | Built and merged (backup/restore, release build, icon and logo, install guide). Manual run of [docs/M8_TEST_CHECKLIST.md](docs/M8_TEST_CHECKLIST.md) pending |

**Next:** the client pilot (started 2026-12-19, running v1.1.0; main is v1.5.7: recurring reminders in v1.4.0, VAT reminders in v1.5.0 to v1.5.5, including Mark as Received on the VAT toast and opening a reminder from a toast; v1.5.7 repairs the Start with Windows task when Docket was moved to another folder) also covers Windows toast pop-ups on the Outlook machine, which have not been tested there yet. Fixes from the pilot and from the M8 checklist go into follow-up PRs. Further ideas are listed, unscheduled, in [docs/PHASE_2_PLAN.md](docs/PHASE_2_PLAN.md).

**Known limits:** the date picker on the detail form shows dates in the Windows short format (for example 2026/11/03) while lists show "3 Nov 2026" (user decision to leave it). Windows toasts use native styling without the Docket logo. Not run on Windows: attachment drag, Explorer file and 25 MB+ email imports (M3), sleep/wake, due-today by clock change and the 4+ digest (M5).

The app can:
- Read emails dragged from Classic Outlook onto the dashboard drop zone (or anywhere in the window, or chosen with **Import Email**), parse them, check for duplicates, and register each one as a reminder (due date, reminder preference, notes). The original `.msg` and attachments are stored locally.
- Show a **Dashboard** (Due Today / Upcoming / Overdue tiles, upcoming payments, a month calendar where a day can be clicked, recent activity, initials badge from the Windows profile) and the lists **Due Today**, **Upcoming**, **Overdue**, **All Reminders**, **Paid** and **Archive**, with search and sort, status-coloured rows and count badges in the menu.
- Edit a reminder, mark it paid or reopen it, snooze it (tomorrow, 3 days, 1 week; never past the next occurrence of a repeating reminder), archive or restore it, permanently delete it from the Archive, archive several at once, and open the stored email and attachments (executable files warn first). A prompt offers to archive long-overdue reminders (number of days is a setting).
- Notify with native Windows toasts (reminder date, due date, then daily while overdue; more than three at once become one summary) with Snooze, Mark as paid (Done for repeating reminders) and Open Docket buttons that also work when Docket is closed. Closing the window keeps Docket in the tray; a second launch brings the first window forward; Settings can start Docket at sign-in (optionally in the tray).
- Create **recurring reminders** by hand (v1.4.0): weekly (Mon to Sun) or monthly (day of month, last day in short months), with optional files and notes, from the **+ New recurring reminder** button on the lists and the dashboard. They share the lists and toasts but carry a Recurring tag; **Done** finishes the period and the reminder returns next period, a missed one stays Overdue ("Missed N times") until Done, and **Stop repeating** archives it after a warning. See [docs/RECURRING_REMINDERS_DESIGN.md](docs/RECURRING_REMINDERS_DESIGN.md).
- Create **VAT reminders** from your VAT Excel workbook (v1.5.0): choose the workbook in Settings, import, and Docket makes one reminder per customer for the period (code and name only, never amounts; it reads a copy and never changes your file). Follow each one through **Received**, **Captured**, **VAT Captured** (forward only; any of them stops the notices, the last archives the reminder). A **VAT only** filter is on every list. The dashboard has **Import VAT customers**, shows every open reminder with single-select **VAT / Recurring / Standard** filter buttons (kept while the app runs), and each VAT row has a button that offers the next status (v1.5.2); a coloured pill shows where each one stands: grey Not started, blue Received, violet Captured (v1.5.3). See [docs/VAT_REMINDERS_DESIGN.md](docs/VAT_REMINDERS_DESIGN.md).
- Back up the database and stored emails from Settings (also automatically once a week, Monday or Friday; every backup is complete; the newest N of each kind are kept; N is "Backups to keep", default 10) and restore one at the next start; the data from before a restore is kept.
- Open a built-in **How To** guide from the menu (a modern, searchable page with a light and dark mode and full-size screenshots, bundled in the exe; see [docs/HOWTO_GUIDE.md](docs/HOWTO_GUIDE.md)).
- Ship as one self-contained exe plus a zip (no .NET needed). The "Delete all test data" button exists in Debug builds only.

Phase 2 (done, v1.1.0): choose the accent colour from six colours in Settings (applied and saved at once) and automatic weekly backups. Details: [docs/DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md).

## Roadmap
[![Docket roadmap timeline](docs/roadmap/roadmap-timeline.png)](docs/ROADMAP.md)

See [docs/ROADMAP.md](docs/ROADMAP.md) for the full visual roadmap, including every screen and what has been verified.

## Requirements
- Windows 10 or 11 (64-bit).
- To import: **Classic** Outlook for Microsoft 365. New Outlook and Outlook on the web do not support this drag format.
- Run Docket and Outlook at the same privilege level (both normal, not "as administrator"), otherwise Windows blocks the drop.
- To build from source: the .NET 10 SDK. The published app needs no .NET installed.

## Build, test, run
```
dotnet build Docket.sln
dotnet test Docket.sln
Run-Docket.cmd            # builds and starts the app from source
```
Self-contained single-file build (runs on a PC without .NET): `Publish-Docket.cmd` creates `publish\Docket.exe` and `dist\Docket-win-x64.zip`. Install guide, data folder and backup/restore: `docs/INSTALL.md`.

Data (database, emails, attachments, logs, backups) lives in `%LocalAppData%\Docket\Data`. The location is recorded in `%LocalAppData%\Docket\bootstrap.json`.

## Project layout
```
src/Docket.Core            domain rules and interfaces (no WPF, EF, Outlook or Win32 types)
src/Docket.Infrastructure  SQLite/EF Core, Outlook drop reader, MSG parsing, file storage, settings
src/Docket.Desktop         WPF app (MVVM), composition root
tests/Docket.UnitTests     Core logic
tests/Docket.IntegrationTests  real SQLite and temp folders; MSG fixtures are generated, never real emails
assets/branding            logo and icon masters
tools/                     screenshot script
poc/                       the throwaway M1 Outlook proof of concept
docs/                      specification, architecture, ADRs, design guidelines, test checklists
```

## Documentation
- [CLAUDE.md](CLAUDE.md): working rules for Claude Code sessions
- [docs/PROJECT_SPECIFICATION.md](docs/PROJECT_SPECIFICATION.md), [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/DATABASE_DESIGN.md](docs/DATABASE_DESIGN.md)
- [docs/OUTLOOK_INTEGRATION.md](docs/OUTLOOK_INTEGRATION.md), [docs/M1_FINDINGS.md](docs/M1_FINDINGS.md), [docs/NOTIFICATION_DESIGN.md](docs/NOTIFICATION_DESIGN.md)
- [docs/UI_DESIGN_GUIDELINES.md](docs/UI_DESIGN_GUIDELINES.md) (current "Mint" design), [docs/BRANDING_GUIDELINES.md](docs/BRANDING_GUIDELINES.md) (logo and icon rules; applied in M8)
- [docs/DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md), [docs/ROADMAP.md](docs/ROADMAP.md) (visual roadmap)
- [docs/DECISIONS/](docs/DECISIONS/): ADR-001 tech stack, ADR-002 email import, ADR-003 background processing, ADR-004 UI styling
- [docs/INSTALL.md](docs/INSTALL.md): install, data folder, backup and restore
- Manual test checklists: [M2](docs/M2_TEST_CHECKLIST.md), [M3](docs/M3_TEST_CHECKLIST.md), [M4](docs/M4_TEST_CHECKLIST.md), [M5](docs/M5_TEST_CHECKLIST.md), [M6](docs/M6_TEST_CHECKLIST.md), [M7](docs/M7_TEST_CHECKLIST.md), [M8](docs/M8_TEST_CHECKLIST.md)
