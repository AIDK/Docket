> **Naming note:** This is the original master prompt with the app renamed from "Invoice Reminder" to **Docket** (solution, projects, data directory, repo). The main entity `InvoiceReminder` is renamed `PaymentReminder` so it does not clash with the app/namespace naming. Target framework changed from .NET 8 to .NET 10 (user-approved 2026-12-16). Otherwise unchanged. See ADR-001 for deviations.

# Project: Docket

## 1. Your role

Act as a senior C#/.NET software architect and developer.

Help me design and incrementally build a Windows desktop application called **Docket**.

Treat this as a structured software engineering project, not a one-shot code-generation exercise. Prioritise clean architecture, maintainable code, sensible separation of concerns, testing and a polished user interface.

I am an experienced C#/.NET developer. Discuss architectural decisions and technical trade-offs with me without oversimplifying them.

**Do not build the entire application immediately.** Work through clearly defined milestones. Each milestone must be planned, implemented, tested and reviewed before proceeding.

---

## 2. Project overview

Docket is a local Windows desktop application that lets me register emails received in Microsoft Outlook as payment reminders.

The primary use case is tracking supplier invoices that need to be paid by a particular date.

Intended workflow:

1. I receive an invoice email in Microsoft Outlook.
2. I manually assign the Outlook category `To Pay` and optionally flag the email.
3. I drag the email from Outlook into Docket.
4. The application imports the original email and its attachments.
5. The application extracts basic email metadata.
6. I enter the payment due date and reminder preferences.
7. The application saves the reminder and associated email files locally.
8. A background process checks upcoming payment dates.
9. Windows displays a notification when a reminder becomes due.
10. I can mark the invoice as paid, snooze it or open the imported email.

The application must work independently of Outlook after an email has been imported. Normal operation must not require an internet connection.

---

## 3. Technology stack

Use this stack unless a technical limitation requires a proposed change. Discuss changes with me before implementing them.

| Component | Technology |
|---|---|
| Operating system | Windows 11 |
| Framework | .NET 10 (changed from .NET 8, user-approved) |
| Desktop UI | WPF |
| UI architecture | MVVM |
| Database | SQLite |
| ORM | Entity Framework Core |
| Background processing | .NET BackgroundService |
| Notifications | Windows Toast Notifications |
| Startup | Windows Task Scheduler |
| Dependency injection | Microsoft.Extensions.DependencyInjection |
| Logging | Microsoft.Extensions.Logging |
| Testing | xUnit |
| Email integration | Windows OLE drag-and-drop |
| Email format | Outlook MSG |
| MSG parsing | Evaluate MsgReader or a suitable maintained alternative |

Use NuGet packages where appropriate. Before adding a dependency, check maintenance status, .NET 8 compatibility and licence. Avoid unnecessary dependencies and document important choices.

Do not introduce a web server, cloud database, REST API or external hosting infrastructure. This is a standalone desktop application.

---

## 4. Architecture

Use a layered architecture with clear responsibilities.

Initial solution structure:

```text
Docket/
├── Docket.Desktop/
├── Docket.Core/
├── Docket.Infrastructure/
├── Docket.UnitTests/
└── Docket.IntegrationTests/
```

### Desktop

Responsible for WPF windows and controls, ViewModels, navigation, drag-and-drop UI, user interactions and system tray integration.

### Core

Responsible for domain entities, business rules, interfaces, reminder logic, status management and validation.

Core must not depend on WPF, Outlook or Entity Framework.

### Infrastructure

Responsible for SQLite, Entity Framework Core, email import, MSG parsing, attachment storage, Windows notifications, background processing and file management.

Use dependency injection to connect the layers. Follow MVVM conventions and avoid placing business logic in code-behind files.

---

## 5. Functional requirements

### 5.1 Outlook email import

The application must support dragging emails from **Classic Outlook for Microsoft 365** into a designated drop zone.

The user drags the actual email message, not an individual attachment.

The application must:

- Accept Outlook email drag-and-drop operations.
- Support multiple emails being dragged simultaneously.
- Detect Outlook-provided data formats.
- Handle virtual file data exposed through Windows OLE.
- Retrieve the complete email message.
- Save the message as an MSG file.
- Extract basic email metadata.
- Extract all attachments.
- Preserve the original email.
- Handle embedded images and inline attachments appropriately.
- Handle large emails and multiple attachments.
- Detect duplicate imports.
- Report import errors clearly.

**Critical technical detail:** Do not assume Outlook always provides a physical MSG file through `CF_HDROP`. Investigate and implement the appropriate OLE formats, including `FileGroupDescriptorW` and `FileContents`, where applicable.

Use asynchronous processing where appropriate. Do not block the UI thread while importing large emails or attachments.

Before implementing the complete import functionality, create a small proof of concept that verifies:

1. Dragging an email from Classic Outlook.
2. Receiving the Outlook data object.
3. Retrieving the virtual MSG file.
4. Saving the MSG file locally.
5. Reading its subject and sender.
6. Extracting multiple attachments.

Do not proceed with the full import implementation until this proof of concept works.

### 5.2 Email metadata

Extract and store:

- Subject.
- Sender display name.
- Sender email address.
- Recipients where available.
- Received date.
- Email body, where supported.
- Original MSG file path.
- Import date.

Do not attempt to interpret invoice documents.

### 5.3 Attachment management

Preserve all attachments.

The application must:

- Extract every attachment from the imported email.
- Preserve original filenames where possible.
- Store attachments in the application's data directory.
- Support multiple attachments per email.
- Handle duplicate filenames safely.
- Record file sizes and content types.
- Allow the user to open an attachment.
- Allow the user to open the containing email.

Handle embedded images, inline attachments and large attachments appropriately.

Do not read PDF contents or perform OCR. Do not extract invoice amounts or invoice numbers automatically.

### 5.4 Payment reminder registration

After an email is imported, display a registration screen.

Automatically populate available email metadata.

Allow the user to enter:

- Supplier name.
- Payment due date.
- Reminder date or reminder offset.
- Optional notes.

Reminder preferences:

- On the due date.
- One day before.
- Three days before.
- Seven days before.
- Custom reminder date.

Allow the user to save or cancel the registration and edit reminders later.

### 5.5 Reminder status

Support:

- Pending.
- Due Today.
- Overdue.
- Paid.
- Cancelled.

Due Today and Overdue should be calculated from due date and current status rather than requiring unnecessary manual database updates.

The user must be able to mark an invoice as paid, reopen a paid reminder if necessary, cancel a reminder, snooze a notification, edit the due date and add notes.

Record completion dates where appropriate.

**Archive and delete (added 2026-12-17, user-approved):**
- "Archive" is the UI label for the stored Cancelled status. Archived reminders disappear from the Dashboard, active lists, tile counts and notifications, stay searchable, and can be restored.
- A new "Archive" sidebar view lists archived reminders (paid reminders older than 90 days may also be shown there).
- Permanent delete is available only from the Archive view, after a confirmation dialog. It removes the database record and the stored copy of the email and attachments; the original email in Outlook is never touched.
- Lists support multi-select for bulk archive.
- Long overdue: a reminder overdue for N days (default 30, configurable in Settings) is never hidden automatically. It shows a banner offering Mark paid, Archive or Keep, and its overdue notifications stop until the user chooses Keep (which resets the prompt for another N days).

### 5.6 Dashboard

Provide an overview with:

- Due Today.
- Upcoming.
- Overdue.
- Recently Completed.
- All Reminders.

Display email-related information, not automatically extracted invoice information:

- Email subject.
- Supplier.
- Sender.
- Received date.
- Payment due date.
- Reminder status.

Do not display invoice amounts unless they are manually entered in a future feature.

Provide actions to open the imported email and its attachments. Include sorting and basic filtering.

### 5.7 Background reminder processing

Implement a background reminder service using `.NET BackgroundService`.

It must:

- Check the database periodically.
- Identify reminders requiring notification.
- Respect configured reminder dates and times.
- Avoid duplicate notifications.
- Handle overdue reminders.
- Recover reminders missed while the computer was switched off.
- Respect the user's local time zone.
- Record notification history.

The service must continue operating while the main window is minimised or hidden in the system tray.

Do not implement this as a Windows Service initially. The desktop application will host the background service.

### 5.8 Windows notifications

Use Windows Toast Notifications.

Notifications should include supplier or sender, email subject, due date and reminder type.

Where supported, provide actions such as Open application, Mark as paid and Snooze.

Notifications must not depend on the main application window being visible.

Document any Windows notification registration or packaging requirements.

### 5.9 Windows startup and system tray

Support:

- Starting automatically when the user logs into Windows.
- Starting minimised.
- Running in the system tray.
- Restoring the main window from the tray.
- Minimising to the tray.
- Explicitly exiting the application.

Closing the main window should minimise it to the system tray by default.

Provide an option to disable automatic startup.

Use Windows Task Scheduler or another appropriate per-user startup mechanism. Do not use a Windows Service for interactive notifications.

---

## 6. Database design

Use SQLite with Entity Framework Core.

Initially create the following entities.

### PaymentReminder

Suggested fields:

- `Id` (Guid)
- `Subject`
- `SenderName`
- `SenderEmail`
- `Recipients`
- `EmailReceivedDate`
- `EmailBody`
- `OriginalEmailPath`
- `SupplierName`
- `DueDate`
- `ReminderDate`
- `Status`
- `Notes`
- `ImportedDate`
- `CompletedDate`
- `CreatedDate`
- `ModifiedDate`

### Attachment

Suggested fields:

- `Id` (Guid)
- `PaymentReminderId`
- `FileName`
- `StoredFileName`
- `FilePath`
- `ContentType`
- `FileSize`
- `CreatedDate`

### NotificationHistory

Suggested fields:

- `Id` (Guid)
- `PaymentReminderId`
- `NotificationType`
- `ScheduledDate`
- `SentDate`
- `Status`
- `ErrorMessage`

### ApplicationSettings

Store configurable settings such as startup preference, notification time, default reminder preference, background check interval, application theme, and database/storage configuration.

Use proper relationships and indexes. Use migrations for schema changes.

Use UTC for persisted timestamps where appropriate, while handling date-only payment deadlines and local notification times correctly. Avoid storing redundant calculated values.

---

## 7. Local file storage

Use a configurable local application data directory.

Suggested structure:

```text
DocketData/
├── Database/
│   └── reminders.db
├── Emails/
│   └── 2026/
│       └── 12/
│           └── {ReminderId}/
│               ├── original.msg
│               └── attachments/
├── Backups/
└── Logs/
```

Requirements:

- Keep emails and attachments organised by reminder.
- Prevent filename collisions.
- Avoid modifying the original email.
- Handle file operations safely.
- Handle missing files gracefully.
- Provide a backup mechanism.

The original MSG file is the source of truth for the imported email.

Use safe backup procedures for SQLite, accounting for its write-ahead logging mode if enabled.

---

## 8. UI and visual design guidelines

Use a modern Windows 11 / Fluent-inspired design.

**Design direction: Modern Windows productivity application.**

Visual characteristics:

- Light theme initially.
- Clean white and subtle grey backgrounds.
- Modern typography.
- Rounded cards and buttons.
- Subtle borders.
- Clear spacing.
- Minimal visual clutter.
- Consistent icons.
- Native-feeling Windows desktop interactions.

Avoid old-fashioned WinForms styling, dense traditional accounting software interfaces, excessive gradients, excessive accent colours, unnecessary decoration and oversized dashboard cards.

### Main application layout

Use a persistent left navigation sidebar.

Navigation:

1. Dashboard.
2. Due Today.
3. Upcoming.
4. Overdue.
5. All Reminders.
6. Paid.
7. Settings.

The main content area adapts to the selected navigation item.

The dashboard should have:

- A page heading.
- A short contextual description.
- Summary cards for Due Today, Upcoming and Overdue.
- An upcoming payment list.
- A clearly visible email drop zone or import action.

The drop zone should be obvious without dominating the interface.

### Email registration screen

Include:

- Email subject.
- Sender.
- Received date.
- Supplier name.
- Payment due date.
- Reminder preference.
- Notes.
- Attachment list.

Clearly distinguish automatically imported email information from manually entered reminder information.

### Design consistency

Create reusable WPF styles, resource dictionaries and controls.

Use a consistent spacing, typography, colour and icon system. Keep the application responsive and avoid blocking UI operations.

Document design decisions in `UI_DESIGN_GUIDELINES.md`.

Do not implement a completely different visual design in each milestone.

---

## 9. Security and reliability

The application stores potentially sensitive supplier correspondence and financial documents.

Therefore:

- Store everything locally by default.
- Do not transmit emails or attachments externally.
- Never log email bodies or sensitive attachment contents.
- Validate imported files.
- Handle corrupted MSG files.
- Handle unavailable attachment files.
- Prevent duplicate imports.
- Handle database errors gracefully.
- Avoid data loss during failed imports.
- Use transactional database operations where appropriate.
- Maintain a recoverable backup strategy.

Do not execute or automatically open imported attachments.

---

## 10. Development methodology and milestones

**Do not attempt to implement every feature at once.**

Follow these milestones.

### Milestone 0 – Project planning and documentation

Before writing application code:

1. Review this specification.
2. Inspect the current working directory.
3. Establish the project directory structure.
4. Create `CLAUDE.md`.
5. Create the documentation files listed below.
6. Document the proposed architecture.
7. Identify technical risks.
8. Create the development roadmap.
9. Identify dependencies and licensing considerations.

Present the proposed architecture and documentation for review.

Do not start implementing the application yet.

### Milestone 1 – Outlook drag-and-drop proof of concept

Create a small WPF application that can:

1. Accept an email dragged from Classic Outlook.
2. Inspect available OLE data formats.
3. Retrieve the virtual MSG file.
4. Save the MSG file locally.
5. Parse the MSG file.
6. Display the email subject and sender.
7. Extract multiple attachments.

Test with:

- An email without attachments.
- An email with one PDF attachment.
- An email with multiple attachments.
- An email with embedded images.
- Multiple emails dragged simultaneously.
- A relatively large email.

Document findings and limitations.

Do not proceed until the import mechanism has been validated.

### Milestone 2 – Application foundation

Create the actual WPF solution.

Implement:

- Layered architecture.
- Dependency injection.
- MVVM.
- SQLite.
- Entity Framework Core.
- Initial entities.
- Database migrations.
- Logging.
- Application settings.

Create the basic application shell and navigation.

### Milestone 3 – Email import and storage

Implement the validated Outlook integration:

- Drag-and-drop.
- Email parsing.
- MSG storage.
- Attachment extraction.
- Duplicate detection.
- Import validation.
- Import error handling.

### Milestone 4 – Reminder management

Implement:

- Invoice registration.
- Due dates.
- Reminder preferences.
- Editing reminders.
- Status management.
- Mark as paid.
- Snooze.
- Cancel.

### Milestone 5 – Background reminder engine

Implement:

- BackgroundService.
- Scheduled checks.
- Due-date calculations.
- Overdue detection.
- Missed reminder recovery.
- Notification history.
- Duplicate notification prevention.

### Milestone 6 – Windows notifications and startup

Implement:

- Windows Toast Notifications.
- Notification actions where supported.
- System tray functionality.
- Start with Windows.
- Start minimised.
- Graceful application shutdown.

### Milestone 7 – Dashboard and refinement

Implement and refine:

- Dashboard.
- Due Today.
- Upcoming.
- Overdue.
- All Reminders.
- Paid.
- Search and filtering.
- Sorting.
- Attachment access.
- Email access.

### Milestone 8 – Testing and release

Implement:

- Unit tests.
- Integration tests.
- Import edge-case tests.
- Reminder scheduling tests.
- Database recovery tests.
- Application startup tests.
- Error handling.
- Release publishing.

Create a self-contained Windows deployment where practical. Document installation and configuration.

---

## 11. Documentation requirements

Create and maintain:

```text
CLAUDE.md
README.md

docs/
├── PROJECT_SPECIFICATION.md
├── ARCHITECTURE.md
├── UI_DESIGN_GUIDELINES.md
├── DATABASE_DESIGN.md
├── OUTLOOK_INTEGRATION.md
├── NOTIFICATION_DESIGN.md
├── DEVELOPMENT_ROADMAP.md
└── DECISIONS/
    ├── ADR-001-TECH-STACK.md
    ├── ADR-002-EMAIL-IMPORT.md
    └── ADR-003-BACKGROUND-PROCESSING.md
```

`CLAUDE.md` must contain persistent development rules and instructions for future Claude Code sessions.

Update documentation whenever an architectural decision or implementation detail changes.

The roadmap must clearly identify:

- Not started.
- In progress.
- Completed.
- Blocked.

---

## 12. Rules for working with me

These rules are mandatory:

1. Never implement multiple milestones without my approval.
2. At the start of each milestone, explain what you intend to build.
3. Identify technical risks before implementation.
4. Present important architectural decisions and explain their trade-offs.
5. Do not introduce unnecessary complexity.
6. Do not add features outside the specification without discussing them first.
7. Write maintainable, production-quality C# code.
8. Follow SOLID principles where appropriate.
9. Use asynchronous operations for I/O-bound work.
10. Use proper dependency injection.
11. Avoid large classes with multiple responsibilities.
12. Avoid unnecessary abstractions.
13. Write meaningful unit tests.
14. Do not leave critical functionality as TODO placeholders.
15. Do not claim functionality works without testing it.
16. Update documentation as development progresses.
17. Keep the application architecture consistent across milestones.
18. If a requirement is not feasible, explain why and propose alternatives rather than silently changing the design.

After completing each milestone:

- Summarise what was implemented.
- List files created or modified.
- Explain important technical decisions.
- Report tests executed and results.
- Identify outstanding issues.
- Update the development roadmap.
- Wait for my approval before proceeding.

If an important ambiguity arises, ask me before making a significant architectural assumption.

---

## 13. Initial task

We are starting with **Milestone 0**.

Your immediate task is to:

1. Review the complete project specification.
2. Inspect the current working directory.
3. Propose the final project structure.
4. Create the documentation files.
5. Create `CLAUDE.md` with persistent development instructions.
6. Produce an initial architecture document.
7. Identify the biggest technical risks, particularly Outlook OLE drag-and-drop and MSG attachment extraction.
8. Produce a milestone-by-milestone development roadmap.

**Do not create the full WPF application yet.**

**Do not begin Milestone 1 until I have reviewed and approved the planning work.**

The objective is to establish a solid engineering foundation before writing application code.
