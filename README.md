# Docket

Docket is a local Windows desktop app that turns emails in Classic Outlook into payment reminders. Drag an invoice email in, set a due date, and Docket keeps the original email and attachments on your machine and reminds you when payment is due. Nothing leaves your computer, and Outlook is not needed after the import.

## Status
| Milestone | State |
|---|---|
| M0 Planning and documentation | Done |
| M1 Outlook drag-and-drop proof of concept | Done (go) |
| M2 Application foundation (shell, settings, database, logging) | Done |
| M3 Email import and storage | Done; verified on Classic Outlook for normal email drags |
| M4 Reminder management | Done; verified on Classic Outlook |
| M5 Background engine | Done; sleep/wake, due-today and digest checks not run on Windows (automated tests only) |
| M6 Notifications and startup | Done; toasts, buttons, tray, Settings checkboxes and footer verified on Windows. A real sign-in start (reboot) is not yet tested |
| M7 Dashboard | Next (starts only on the user's go) |
| M8 Release | Not started |

The app can currently:
- Read emails dragged from Classic Outlook onto the **Import email** page (parse, attachments, duplicate check) and register each one as a reminder on a registration form (due date, reminder preference, notes).
- List reminders on **Due Today**, **Upcoming**, **Overdue**, **All Reminders**, **Paid** and **Archive** pages. The lists are card-style tables with a status-coloured bar on each row, and the sidebar shows count badges for Due Today, Upcoming and Overdue.
- Open a reminder to edit it, mark it paid or reopen it, snooze it (tomorrow, 3 days, 1 week), archive or restore it, and permanently delete it from the Archive. Several reminders can be archived at once, and a prompt offers to archive reminders that have been overdue for a long time (the number of days is a setting).
- At startup, set aside stored email folders that no reminder owns (into an `Orphaned` folder) instead of deleting them.

M5 and M6: the background engine decides what is due and Docket shows it as a Windows toast (reminder date, due date, then daily while overdue; more than three at once become one summary). A toast has Snooze, Mark as paid and Open Docket buttons, which work even when Docket is closed. Closing the window keeps Docket running in the tray (Exit is in the tray menu), a second launch brings the first window forward, and Settings can start Docket when you sign in to Windows (optionally straight to the tray). Not built yet: the dashboard, search and opening emails or attachments from a reminder (M7), and the release build (M8). Native Windows toasts are kept (user decision); the Docket logo is added in the final branding pass. Phase 2 idea: choose the accent colour from a set of pastel colours in Settings. Details: [docs/DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md).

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
poc/                       the throwaway M1 Outlook proof of concept
docs/                      specification, architecture, ADRs, design guidelines, test checklists
```

## Documentation
- [CLAUDE.md](CLAUDE.md): working rules for Claude Code sessions
- [docs/PROJECT_SPECIFICATION.md](docs/PROJECT_SPECIFICATION.md), [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/DATABASE_DESIGN.md](docs/DATABASE_DESIGN.md)
- [docs/OUTLOOK_INTEGRATION.md](docs/OUTLOOK_INTEGRATION.md), [docs/M1_FINDINGS.md](docs/M1_FINDINGS.md), [docs/NOTIFICATION_DESIGN.md](docs/NOTIFICATION_DESIGN.md)
- [docs/UI_DESIGN_GUIDELINES.md](docs/UI_DESIGN_GUIDELINES.md) (current "Mint" design), [docs/BRANDING_GUIDELINES.md](docs/BRANDING_GUIDELINES.md) (logo and icon rules, applied in the final pass)
- [docs/DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md)
- [docs/DECISIONS/](docs/DECISIONS/): ADR-001 tech stack, ADR-002 email import, ADR-003 background processing, ADR-004 UI styling
- Manual test checklists: [M2](docs/M2_TEST_CHECKLIST.md), [M3](docs/M3_TEST_CHECKLIST.md), [M4](docs/M4_TEST_CHECKLIST.md), [M5](docs/M5_TEST_CHECKLIST.md), [M6](docs/M6_TEST_CHECKLIST.md)
