# Docket

Docket is a local Windows desktop app that turns emails in Classic Outlook into payment reminders. Drag an invoice email in, set a due date, and Docket keeps the original email and attachments locally and notifies you when payment is due. Everything stays on your machine; Outlook is not needed after import.

**Status:** Milestone 0 (planning and documentation). No application code yet. See [docs/DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md).

## Planned stack
.NET, WPF (MVVM), SQLite with EF Core, `BackgroundService`, Windows toast notifications, Task Scheduler startup. Details and open decisions: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Documentation
- [CLAUDE.md](CLAUDE.md): working rules for Claude Code sessions
- [docs/PROJECT_SPECIFICATION.md](docs/PROJECT_SPECIFICATION.md)
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- [docs/DATABASE_DESIGN.md](docs/DATABASE_DESIGN.md)
- [docs/OUTLOOK_INTEGRATION.md](docs/OUTLOOK_INTEGRATION.md)
- [docs/NOTIFICATION_DESIGN.md](docs/NOTIFICATION_DESIGN.md)
- [docs/UI_DESIGN_GUIDELINES.md](docs/UI_DESIGN_GUIDELINES.md)
- [docs/DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md)
- [docs/DECISIONS/](docs/DECISIONS/): ADR-001 tech stack, ADR-002 email import, ADR-003 background processing

## Build and run
Not available yet (arrives in Milestone 1/2).
