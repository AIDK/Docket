# ADR-001: Technology stack

Status: **Accepted** (the target framework and the deviations below were approved by the user in M0, 2026-12-16; the stack is in use since M2).

## Context
Local Windows desktop app, single user, private financial correspondence, no network dependency. User is an experienced C#/.NET developer.

## Decision
- WPF + MVVM (CommunityToolkit.Mvvm), Microsoft.Extensions hosting/DI/logging.
- SQLite + EF Core with migrations; WAL mode.
- Unpackaged, self-contained win-x64 deployment (not MSIX).
- **Requirement (user, 2026-12-17): the final Docket product must run on a machine with no .NET installed.** It ships self-contained (runtime bundled, `--self-contained true`, win-x64). A framework-dependent build is not an acceptable release artifact. The M1 PoC already follows this (single-file self-contained exe, about 65 MB). Consequences: larger download, no automatic runtime security updates (Docket must be re-released to pick up .NET patches), and the installer/zip and its docs must not mention a .NET prerequisite. To be verified by running the published build on a clean machine/VM without .NET (M8 checklist row 8; not yet run).
- xUnit for tests.
- **Target framework (approved):** .NET 10, `net10.0-windows10.0.19041.0`, replacing the spec's .NET 8 (out of Microsoft support since November 2026). Package compatibility was checked in M2 and M3.
- **Deviations from the spec naming/layout:** app named Docket; entity `PaymentReminder`; `src/` and `tests/` folders.
- **Added columns** beyond the spec (`ContentHash`, `MessageId`, `ReminderPreference`, `SnoozedUntil`, `IsInline`, `ContentId`) needed for duplicate detection, editable reminders, snooze and inline attachments. See DATABASE_DESIGN.md.
- Logging file output needs a provider; Serilog file sink (in use) behind MS Logging abstractions.

- **Licensing guard (user request, 2026-12-16):** no paid or restrictive-licence libraries. FluentValidation is **not** used: validation is plain code in Core (a few rules on a small domain). I could not confirm FluentValidation's current licence terms, so it is excluded unless re-checked and approved. FluentAssertions 8+ is commercial, so tests use plain xUnit assertions (or Shouldly after a licence check). Every package's licence is re-verified before adding.
- `PaymentReminder` (approved by the user) is only the name of the Core entity and its table: one email plus its due date and reminder settings. The application, solution and projects are all named Docket.

## Consequences
MSIX is avoided to keep free file-system and startup access, at the cost of explicit toast identity setup (NOTIFICATION_DESIGN.md). Self-contained publish increases size but removes runtime installation.

## Alternatives considered
WinUI 3 (better Fluent, but heavier packaging and weaker drag-drop interop with COM); Windows Service (cannot show interactive toasts; rejected by spec); registry Run key for startup (simpler, but the spec prefers Task Scheduler).
