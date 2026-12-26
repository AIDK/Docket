# CLAUDE.md — Docket

Persistent instructions for every Claude Code session on this repo. Read this first, then `docs/DEVELOPMENT_ROADMAP.md` for current status.

## What this is
**Docket** is a local Windows desktop app (WPF, .NET 10, SQLite) that registers Outlook emails as payment reminders. Full spec: `docs/PROJECT_SPECIFICATION.md`. The name is **Docket** everywhere (solution, projects, namespaces, data dir, docs). Never write "Invoice Reminder" / "InvoiceReminder".

## Mandatory working rules
1. Work milestone by milestone (see roadmap). **Never start a milestone, or implement parts of the next one, without the user's explicit approval.**
2. At the start of a milestone: state what you will build, the risks, and the trade-offs of important decisions.
3. At the end: summarise what was built, files created/modified, key decisions, tests run with results, outstanding issues; update the roadmap; wait for approval.
4. Ask before committing or pushing to GitHub. Never push to `main` without approval.
5. No features outside the spec without discussing first. No critical functionality left as TODO placeholders.
6. Never claim something works unless it was built and tested. Say plainly what was not verified (e.g. anything needing Classic Outlook on the user's machine).
7. Update docs and ADRs whenever a decision or implementation detail changes.
8. If a requirement is infeasible, explain and propose alternatives; do not silently change the design.
9. Free/OSS licences only. Do not use FluentValidation or FluentAssertions 8+ (see ADR-001); validation is plain code in Core.
10. Before adding a NuGet package: check maintenance, target-framework compatibility and licence; record it in `docs/ARCHITECTURE.md` (dependency table).
11. Every PR that bumps the version also refreshes the visual roadmap: `docs/roadmap/data.js` (version, test counts, PR count, items), both PNG exports, the README line and the `docs/ROADMAP.md` header (steps in `docs/ROADMAP.md`).

## Architecture rules
- Projects: `Docket.Desktop` (WPF/MVVM, tray), `Docket.Core` (domain, rules, interfaces; **no** WPF/EF/Outlook/Win32 references), `Docket.Infrastructure` (EF Core SQLite, MSG import, storage, toasts, background service, startup), `Docket.UnitTests`, `Docket.IntegrationTests`.
- Dependencies point inward: Desktop → Core ← Infrastructure; Desktop composes Infrastructure via DI at the composition root only.
- MVVM: no business logic in code-behind. Code-behind only for view-only concerns (e.g. forwarding OLE drop events to a command/service).
- Async for all I/O. Never block the UI thread. Pass `CancellationToken`.
- Status Due Today/Overdue is **computed** from `DueDate` + stored status + local date; never persisted. Use an injectable `TimeProvider`/clock for testability.
- Payment due dates are `DateOnly` (local, no time zone). Timestamps are UTC (`DateTime` UTC / `DateTimeOffset`). Notification time-of-day is a local setting.
- The original `.msg` is the source of truth; never modify it.

## Branding
Logo, icon and wordmark rules are in `docs/BRANDING_GUIDELINES.md` (docket.ico = app icon, docket-icon.svg = sidebar, docket-wordmark.svg = docs/branding, colours consistent with the theme, never modify the original SVG masters). Assets were applied in M8 (masters in `assets/branding/`; never modify them). Styling in general: `docs/UI_DESIGN_GUIDELINES.md`.

## Security rules
- Everything stays local. No telemetry, no network calls in normal operation.
- Logging is for debugging, so log generously: ids, Message-ID, subject, sender, sizes, counts, attachment names, and **full exceptions with stack traces**. Never log email body content (plain text, HTML, RTF), attachment contents, or full recipient lists (log the recipient count).
- Never execute or auto-open attachments. Opening is only on explicit user action, via the shell, with a warning for executable extensions.
- Sanitise all file names from emails (invalid chars, reserved names, path traversal, length). Verify the final path stays under the data directory.
- No PDF parsing, OCR or invoice amount/number extraction.

## Code conventions
- C# latest language version supported by the SDK, nullable enabled, warnings as errors in CI, implicit usings on.
- File-scoped namespaces. One public type per file. Small classes, single responsibility, no speculative abstractions.
- Constructor injection only. No service locator. No static mutable state.
- Tests: xUnit; name `Method_Scenario_Expected`. Unit tests for all Core logic; integration tests use real SQLite (temp file or in-memory) and temp directories.
- Prefer re-running only failing tests while fixing.

## Commands
```
dotnet build Docket.sln
dotnet test Docket.sln
dotnet ef migrations add <Name> -p src/Docket.Infrastructure -s src/Docket.Infrastructure -o Persistence/Migrations
```

## Environment notes
- Dev machine: Windows 11, local path `E:\Projects\Docket`, GitHub `https://github.com/AIDK/Docket`.
- Outlook integration targets **Classic Outlook for Microsoft 365** only (New Outlook does not support this drag format). Anything touching Outlook can only be verified manually by the user; provide a test checklist.
- Do not run the app elevated; OLE drag-and-drop from a non-elevated Outlook into an elevated app is blocked by Windows (UIPI).

## Visual verification (screenshots)
Claude can build, launch and screenshot the WPF app (the script has been used on the dev PC through a Remote Control session since PRs 7 and 8; `-SeedFrom` loads sample data) on the dev PC (cloud/Linux sessions cannot run WPF; use a session on this machine):
```
powershell -ExecutionPolicy Bypass -File tools\Capture-Docket.ps1 [-Width 1280 -Height 660] [-Out shots\name.png] [-NoBuild]
```
- Builds Debug, starts `Docket.exe`, waits for the main window, optionally resizes it (outer size, physical px), captures it with `PrintWindow` (intended to work even if the window is covered), then closes the app (it force-kills it after 5 s; only temp data is at risk). Then open the PNG with the Read tool.
- Isolated: the script sets `DOCKET_ROOT` (read by `BootstrapStore.CreateDefault`) to a new temp folder, so the app starts with an empty DB and never touches real data; it aborts before launching if Docket is already running or if the build lacks the override. Because the screenshot is read by Claude, never capture with real data visible (there is no real-data switch).
- Only the main window is captured (not dialogs/toasts/tray). `-Out` is a folder (no extension) with `-AllPages`: the script then clicks each sidebar entry through UI Automation (by exact button name; update the page list in the script when menu entries are renamed) and saves `page-NN-<slug>.png` for every page. It moves the mouse pointer to the screen corner while capturing and restores it afterwards. Other interaction is not scripted; use the computer-use tools for that.
- DPI is the system's current scaling (printed in the output); change Windows display scaling to test other DPIs.
- Screenshots go to `shots\` (git-ignored; do not commit).
