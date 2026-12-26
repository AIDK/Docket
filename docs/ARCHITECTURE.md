# Architecture

Status: accepted; kept up to date through M8 (2026-12-18). All milestones are built; the pilot starts 2026-12-19 (see DEVELOPMENT_ROADMAP.md).

## 1. Solution layout

```text
Docket/
├── Docket.sln
├── CLAUDE.md  README.md
├── docs/
├── src/
│   ├── Docket.Desktop/          WPF app, composition root, tray, toast activation
│   ├── Docket.Core/             domain + rules + abstractions
│   └── Docket.Infrastructure/   EF Core, MSG import, storage, toasts, startup, hosted services
├── tests/
│   ├── Docket.UnitTests/
│   └── Docket.IntegrationTests/
├── assets/branding/              logo and icon masters (see BRANDING_GUIDELINES.md)
├── tools/                        Capture-Docket.ps1 (screenshots on an empty temp database)
├── Run-Docket.cmd  Publish-Docket.cmd
└── poc/                          Milestone 1 throwaway proof of concept (not part of Docket.sln release)
```
`src/` and `tests/` folders are a small addition to the spec's flat layout; the project names are unchanged. Flat layout is a one-line change if preferred.

## 2. Dependency rule
`Desktop → Core ← Infrastructure`. Desktop references Infrastructure only to register services at the composition root. Core references nothing but the BCL.

## 3. Core (no WPF/EF/Outlook)
- **Entities:** `PaymentReminder`, `Attachment`, `NotificationHistory`, `AppSettings` (value model).
- **Rules:** `ReminderRules`, `ReminderTransitions` (Pending→Paid→reopen, Cancelled), `ReminderValidator`, `SnoozeCalculator`, `NotificationPlanner` (which notification slot is due); search, sort, month grid and initials for the lists and dashboard.
- **Abstractions:** `IReminderService`, `IEmailImportService`, `IBackupService`, `IDataResetService`, `INotificationSink`, `IWakeSignal`, `IStartupRegistration`, `ISettingsService` (incl. `SetAccentAsync`), `IBootstrapStore`, `TimeProvider` (BCL).
- Entity name `PaymentReminder` (not `Docket`/`InvoiceReminder`) to avoid colliding with the app namespace.

## 4. Infrastructure
| Area | Content |
|---|---|
| Persistence | `DocketDbContext`, configurations, migrations, repositories, SQLite pragmas (WAL, foreign keys) |
| Import | OLE data-object reader (`FileGroupDescriptorW`/`FileContents`, IStorage/IStream), MSG writer, MSG parser (MsgReader), attachment extraction, duplicate detection, staging + atomic move |
| Storage | data-directory layout, filename sanitising, collision handling, missing-file handling |
| Appearance (Core + Desktop, not Infrastructure) | `AccentPalette` (Core) holds the selectable accent colours; `ThemeService` (Desktop) replaces the accent brushes in the application resources; the choice is `AppSettings.AccentId` |
| Backup | `BackupService`: SQLite `VACUUM INTO` + file copy of `Emails/` into `Backups/backup-<time>` ("Backups to keep" newest of each kind: automatic `backup-auto-<time>` and manual); `ScheduledBackupService` (hosted) makes the weekly automatic backup (`BackupSchedule` in Core decides when it is due); `RestoreApplier` applies a staged restore at the next start, before the database is opened |
| Reminders | `ReminderBackgroundService` (hosted service), scheduling queries |
| Notifications | `NotificationEngine`, `NotificationActionHandler` (`ToastNotificationSink` and `ToastActivationRouter` are in `Docket.Desktop/Notifications`) |
| Maintenance | `DataResetService` (M7 testing aid: empties reminders and stored email folders; Core contract `IDataResetService`; registered in Debug builds only, so it does not exist in the released exe) |
| Startup | `TaskSchedulerStartupRegistration` (per-user logon task via `schtasks.exe`) |

## 5. Desktop
- **M2:** plain `Microsoft.Extensions.DependencyInjection` + logging built in `App.xaml.cs` (the composition root). **M5:** the composition root now builds a generic host (`Host.CreateEmptyApplicationBuilder` with defaults disabled: no config files, no console/event-log logging; Serilog stays the only logger). The host is built first, the database is initialised, then `StartAsync` starts `ReminderBackgroundService`; on exit `StopAsync` runs on a pool thread with a 5 s limit (the one place `OnExit` waits, accepted because the process is ending) before the host is disposed.
- Single-instance enforcement (M6, `SingleInstance`): a named mutex per data folder plus a named event. A second launch raises the event (the first instance shows its window) and exits; a launch from the sign-in task or from a toast does not raise it. A toast click while Docket is running goes straight to the running process through Windows' toast activation, so the mutex is not involved.
- Navigation: sidebar → `INavigationService` → ViewModel-first `DataTemplate`s.
- MVVM via CommunityToolkit.Mvvm (source generators).
- M7: `EmailDropService` receives drops from the whole window (`MainWindow` code-behind only forwards the OLE data object) and files chosen on the dashboard, runs them through `ImportViewModel`, and shows the Import page; `DashboardViewModel` derives tiles, table and calendar from `ListAsync(All)` and activity from `RecentActivityAsync`; `ShellFileOpener` opens stored files through the shell (path checked under the data folder). No new NuGet packages.
- Drop zone: a thin behaviour/control hands the raw `IDataObject` to an `IEmailImportService`; no import logic in code-behind.
- Tray: the WinForms `NotifyIcon` (M6; `UseWindowsForms` is on only for this, and its namespaces are not imported implicitly because they clash with WPF's). No extra package.

## 6. Threading and async
Import and file I/O run off the UI thread with progress reporting and cancellation. COM/OLE `IDataObject` access must occur on the thread that received the drop (STA); the **bytes are read and staged on the drop thread**, then processing continues asynchronously. EF Core uses a context per unit of work (`IDbContextFactory`).

## 7. Time handling
- `DueDate`, custom `ReminderDate`: `DateOnly` (local calendar date).
- `*Date` audit timestamps and notification `SentDate`: UTC.
- Notify time-of-day: local `TimeOnly` setting; a reminder fires at `ReminderDate + NotifyTime` in the system's current local zone (handles DST by resolving the local time at evaluation).

## 7a. Decisions added in M3 review (2026-12-17)
- **Bootstrap file fails fast.** A missing `bootstrap.json` means the default data folder. One that exists but is unreadable (damaged, empty, locked) or holds a relative path stops startup with a message, instead of silently opening an empty database in the default folder and hiding the real data. Cost: a zero-byte file blocks launch until the person moves it aside.
- **`DOCKET_ROOT` override.** If the `DOCKET_ROOT` environment variable holds an absolute path, `BootstrapStore.CreateDefault` uses that folder instead of `%LocalAppData%\Docket` (a relative value is rejected). It exists for tooling only, so `tools\Capture-Docket.ps1` can screenshot the app on an empty temp database without touching real data.
- **Core carries no Windows types.** The drop payload reaches `IEmailImportService` as `DroppedData` (an opaque object); only Infrastructure knows it is the OLE data object.
- **Navigation.** `NavigationService` receives a page factory from the composition root (no container access). The newest click wins when pages load slowly, and selecting the page already shown does nothing.
- **Duplicates by sender.** Emails whose sender is only an Exchange distinguished name (no SMTP address) are matched by content hash and Message-ID only, since the subject + sender + time tier needs an address.
- **Logging (user decision, 2026-12-17).** Log as much as helps tracing a problem email: ids, Message-ID, subject, sender, sizes, counts, full exceptions with stack traces. Never email body content, attachment contents or full recipient lists. See CLAUDE.md.

## 8. Dependencies (candidate; verify at point of use)
| Package | Purpose | Licence | Notes |
|---|---|---|---|
| Microsoft.EntityFrameworkCore.Sqlite (+Design) | ORM | MIT | version must match chosen TFM |
| Microsoft.Extensions.DependencyInjection 10.0.16, Microsoft.Extensions.Logging 10.0.16 | DI container and logging (Desktop); `...Abstractions` 10.0.16 (Infrastructure) | MIT | in use since M2 |
| Microsoft.Extensions.Hosting 10.0.16 (Desktop), Microsoft.Extensions.Hosting.Abstractions 10.0.16 (Infrastructure) | Generic host, `BackgroundService` | MIT | in use since M5; maintained by Microsoft, targets net10.0 |
| Serilog.Extensions.Logging 10.0.0 + Serilog.Sinks.File 8.0.0 | daily rolling file log, 14 files kept; plugged in as an MS Logging provider | Apache-2.0 | in use since M2 (checked: maintained, net10-compatible via netstandard) |
| CommunityToolkit.Mvvm 8.4.2 | MVVM helpers | MIT | in use since M2 |
| Microsoft.EntityFrameworkCore.Sqlite / .Design 10.0.16 | in use since M2 (Design is build-time only, `PrivateAssets=all`) | MIT | EF packages must match the TFM major (11.x is net11-only) |
| xunit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1 | tests (plain asserts, no assertion library) | Apache-2.0 / MIT | in use since M2 |
| MsgReader (Sicos1977) 6.2.1 | parse MSG, extract attachments (Infrastructure) | MIT | in use since M3; maintained, net10.0 build. **Caveat:** its dependency Microsoft.Maui.Graphics drags Windows App SDK, Win2D and MSIX tooling into a `windows10.0.19041.0` project (about 12 packages, 80 MB, and a failing PRI build step on Linux). Docket.Desktop.csproj excludes all of them with `ExcludeAssets="all"`; re-check the list after updating MsgReader (`dotnet build`, then look for `Microsoft.WindowsAppSDK*` in `bin`). |
| DocumentFormat.OpenXml 3.5.1 (Infrastructure) | read the VAT workbook (.xlsm/.xlsx) without Excel and without running macros | MIT | in use since v1.5.0; maintained by Microsoft, targets net8/netstandard2.0 so it runs on net10.0; about 6 MB added to the self-contained exe |
| MsgKit (Sicos1977) 3.1.0 | generate synthetic .msg fixtures (tests only) | MIT | in use since M3; brings MimeKit.Core and OpenMcdf into the test project only |
| OpenMcdf | compound file read/write | MPL-2.0 | not used directly; arrives transitively with MsgReader |
| CommunityToolkit.WinUI.Notifications 7.1.2 (Desktop) | toast builder and unpackaged-app activation (registers the AppUserModelID display name and the COM activator in HKCU, so no Start Menu shortcut is needed) | MIT | in use since M6; checked 2026-12-18: .NET Foundation, targets `net5.0-windows10.0.18362` (works with `net10.0-windows10.0.19041.0`), builds clean with warnings as errors. **Caveat:** the last release is from November 2021 (it is a thin wrapper over stable Windows APIs and still the library Microsoft's docs point to); if it ever breaks, the fallback is hand-written toast XML with `Windows.UI.Notifications` plus our own COM activator. |
| System.Windows.Forms (framework, no package) | tray `NotifyIcon` | MIT (part of .NET) | in use since M6 (replaces the H.NotifyIcon.Wpf idea) |
| `schtasks.exe` (Windows, no package) | per-user logon task for "Start with Windows" | n/a | in use since M6 (replaces the TaskScheduler package idea); see ADR-003 |
| WPF-UI (lepoco) | Fluent styling | MIT | **not used** (decided M2, see ADR-004) |
| xUnit, FluentAssertions or Shouldly, NSubstitute/Moq | tests | Apache-2.0 / varies | FluentAssertions v8+ is commercial for some uses: prefer Shouldly or plain xUnit asserts |

## 9. Packaging
Unpackaged, self-contained, single-file publish (win-x64), handed out as `dist\Docket-win-x64.zip` (exe plus `INSTALL.md`), built by `Publish-Docket.cmd`. No installer; the exe is not code-signed (MSIX is not planned: it changes toast, file-access and startup models). See NOTIFICATION_DESIGN.md for how toasts get their identity (explicit AppUserModelID `Docket.App`, registered by the notifications library; no shortcut).

## 10. Open decisions for the user
1. **Target framework: DECIDED (user, 2026-12-16): .NET 10** (`net10.0-windows10.0.19041.0`), replacing the spec's .NET 8, which left support in Nov 2026.
2. Folder layout with `src/` + `tests/` vs flat. **Decided: `src/` + `tests/`** (ADR-001).
3. Entity rename to `PaymentReminder`. **Decided: yes** (ADR-001).
4. Serilog file sink vs minimal custom file logger. **Decided: Serilog.**
5. Fluent styling. **Decided (M2): built-in WPF Fluent theme as base plus custom Docket dictionaries (Mint style, restyled 2026-12-17); WPF-UI not used. See ADR-004.**
