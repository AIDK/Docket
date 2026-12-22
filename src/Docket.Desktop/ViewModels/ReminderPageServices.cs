using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>What the reminder list and detail view models need, bundled so the list can create detail screens without a service locator.</summary>
public sealed record ReminderPageServices(
    IReminderService Reminders,
    ISettingsService Settings,
    TimeProvider Clock,
    IConfirmationService Confirmation,
    IFileOpener Files,
    IFilePicker FilePicker,
    ILoggerFactory LoggerFactory,
    AppShutdown Shutdown);
