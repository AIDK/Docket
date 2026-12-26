using CommunityToolkit.WinUI.Notifications;
using Docket.Core.Notifications;
using Docket.Core.Settings;
using Microsoft.Extensions.Logging;
using Windows.UI.Notifications;

namespace Docket.Desktop.Notifications;

/// <summary>
/// Shows notifications as Windows toasts. A toast carries only the supplier or sender, the subject and the due date (see
/// <see cref="NotificationText"/>), never the email body or an amount, because it can be read on a locked screen. Buttons on a
/// toast are handled by <see cref="ToastActivationRouter"/>, whether Docket is running or was closed.
/// </summary>
public sealed class ToastNotificationSink(ISettingsService settings, ILogger<ToastNotificationSink> logger) : INotificationSink, INoticeMessenger
{
    private const string Group = "docket";
    private const string DigestTag = "digest";

    public async Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();

        var persistent = await ReadKeepOnScreenAsync(cancellationToken).ConfigureAwait(false);

        if (asDigest)
        {
            Show(BuildDigest(items, persistent), DigestTag);
        }
        else
        {
            foreach (var item in items)
                Show(BuildSingle(item, persistent), item.ReminderId.ToString());
        }

        return DeliveryResult.Sent();
    }

    /// <summary>The option is cosmetic, so a failed settings read must never stop a payment notice: fall back to a normal toast.</summary>
    private async Task<bool> ReadKeepOnScreenAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await settings.GetAsync(cancellationToken).ConfigureAwait(false)).KeepNoticesOnScreen;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not read the keep-notices-on-screen setting; showing a normal toast.");
            return false;
        }
    }

    /// <summary>A short message with no buttons, for example when a button on a toast could not be carried out.</summary>
    public void ShowMessage(string title, string text)
    {
        var content = new ToastContentBuilder()
            .AddArgument(NotificationAction.ActionKey, NotificationAction.ValueOf(NotificationActionKind.Open))
            .AddText(title)
            .AddText(text);
        Show(content, tag: null);
    }

    /// <summary>Whether Windows will show Docket's notifications (the person or a policy can turn them off).</summary>
    public static bool IsEnabled(out NotificationSetting setting)
    {
        setting = ToastNotificationManagerCompat.CreateToastNotifier().Setting;
        return setting == NotificationSetting.Enabled;
    }

    /// <summary>The Reminder scenario keeps a toast on screen until the person acts; it needs a button or a dismiss control, which every toast built here has.</summary>
    private static ToastContentBuilder NewContent(bool persistent)
    {
        var builder = new ToastContentBuilder();
        return persistent ? builder.SetToastScenario(ToastScenario.Reminder) : builder;
    }

    private static ToastContentBuilder BuildSingle(NotificationItem item, bool persistent)
    {
        var builder = NewContent(persistent)
            .AddArgument(NotificationAction.ActionKey, NotificationAction.ValueOf(NotificationActionKind.Open))
            .AddArgument(NotificationAction.ReminderKey, item.ReminderId.ToString())
            .AddText(NotificationText.Title(item), hintMaxLines: 1)
            .AddText(NotificationText.Subject(item), hintMaxLines: 2)
            .AddText(NotificationText.DueLine(item))
            .AddComboBox(
                NotificationAction.SnoozeInputKey,
                NotificationAction.TomorrowChoice,
                item.IsWeekly
                    ? [(NotificationAction.TomorrowChoice, "Snooze until tomorrow"), (NotificationAction.ThreeDaysChoice, "Snooze for 3 days")]
                    : [(NotificationAction.TomorrowChoice, "Snooze until tomorrow"), (NotificationAction.ThreeDaysChoice, "Snooze for 3 days"), (NotificationAction.OneWeekChoice, "Snooze for 1 week")]);

        builder.AddButton(Button("Snooze", NotificationActionKind.Snooze, item.ReminderId, foreground: false));
        if (item.IsVat) // a VAT reminder is never paid: the notice offers its first status instead (the notices stop once it is set)
            builder.AddButton(Button("Mark as Received", NotificationActionKind.MarkReceived, item.ReminderId, foreground: false));
        else
            builder.AddButton(Button(item.IsRecurring ? "Done" : "Mark as paid", NotificationActionKind.MarkPaid, item.ReminderId, foreground: false,
            item.IsRecurring ? item.DueDate.ToString(NotificationAction.DueFormat, System.Globalization.CultureInfo.InvariantCulture) : null));
        builder.AddButton(Button("Open Docket", NotificationActionKind.Open, item.ReminderId, foreground: true));
        return builder;
    }

    private static ToastContentBuilder BuildDigest(IReadOnlyList<NotificationItem> items, bool persistent)
    {
        var builder = NewContent(persistent)
            .AddArgument(NotificationAction.ActionKey, NotificationAction.ValueOf(NotificationActionKind.Open))
            .AddText(NotificationText.DigestTitle(items.Count))
            .AddText(NotificationText.DigestSummary(items));
        builder.AddButton(Button("Open Docket", NotificationActionKind.Open, reminderId: null, foreground: true));
        return builder;
    }

    private static ToastButton Button(string label, NotificationActionKind kind, Guid? reminderId, bool foreground, string? dueDate = null)
    {
        var button = new ToastButton()
            .SetContent(label)
            .AddArgument(NotificationAction.ActionKey, NotificationAction.ValueOf(kind));
        if (reminderId is { } id)
            button.AddArgument(NotificationAction.ReminderKey, id.ToString());
        if (dueDate is not null)
            button.AddArgument(NotificationAction.DueKey, dueDate);

        // Mark as paid and Snooze finish without showing the window; Open Docket brings it forward.
        return foreground ? button : button.SetBackgroundActivation();
    }

    private void Show(ToastContentBuilder content, string? tag)
    {
        var notifier = ToastNotificationManagerCompat.CreateToastNotifier();
        if (notifier.Setting != NotificationSetting.Enabled)
        {
            // Recorded as Failed, so it is tried again the next time Docket starts (for example after the person turns them back on).
            throw new InvalidOperationException($"Windows is not showing Docket's notifications (setting: {notifier.Setting}).");
        }

        var toast = new ToastNotification(content.GetXml());
        if (tag is not null)
        {
            // The same tag replaces an earlier toast for the same reminder instead of stacking one per day in the Action Center.
            toast.Tag = tag;
            toast.Group = Group;
        }

        notifier.Show(toast);
        logger.LogDebug("Toast shown (tag {Tag}).", tag);
    }
}
