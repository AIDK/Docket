using CommunityToolkit.WinUI.Notifications;
using Docket.Core.Notifications;
using Microsoft.Extensions.Logging;
using Windows.UI.Notifications;

namespace Docket.Desktop.Notifications;

/// <summary>
/// Shows notifications as Windows toasts. A toast carries only the supplier or sender, the subject and the due date (see
/// <see cref="NotificationText"/>), never the email body or an amount, because it can be read on a locked screen. Buttons on a
/// toast are handled by <see cref="ToastActivationRouter"/>, whether Docket is running or was closed.
/// </summary>
public sealed class ToastNotificationSink(ILogger<ToastNotificationSink> logger) : INotificationSink
{
    private const string Group = "docket";
    private const string DigestTag = "digest";

    public Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();

        if (asDigest)
        {
            Show(BuildDigest(items), DigestTag);
        }
        else
        {
            foreach (var item in items)
                Show(BuildSingle(item), item.ReminderId.ToString());
        }

        return Task.FromResult(DeliveryResult.Sent());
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

    private static ToastContentBuilder BuildSingle(NotificationItem item)
    {
        var builder = new ToastContentBuilder()
            .AddArgument(NotificationAction.ActionKey, NotificationAction.ValueOf(NotificationActionKind.Open))
            .AddArgument(NotificationAction.ReminderKey, item.ReminderId.ToString())
            .AddText(NotificationText.Title(item), hintMaxLines: 1)
            .AddText(NotificationText.Subject(item), hintMaxLines: 2)
            .AddText(NotificationText.DueLine(item))
            .AddComboBox(
                NotificationAction.SnoozeInputKey,
                NotificationAction.TomorrowChoice,
                (NotificationAction.TomorrowChoice, "Snooze until tomorrow"),
                (NotificationAction.ThreeDaysChoice, "Snooze for 3 days"),
                (NotificationAction.OneWeekChoice, "Snooze for 1 week"));

        builder.AddButton(Button("Snooze", NotificationActionKind.Snooze, item.ReminderId, foreground: false));
        builder.AddButton(Button("Mark as paid", NotificationActionKind.MarkPaid, item.ReminderId, foreground: false));
        builder.AddButton(Button("Open Docket", NotificationActionKind.Open, item.ReminderId, foreground: true));
        return builder;
    }

    private static ToastContentBuilder BuildDigest(IReadOnlyList<NotificationItem> items)
    {
        var builder = new ToastContentBuilder()
            .AddArgument(NotificationAction.ActionKey, NotificationAction.ValueOf(NotificationActionKind.Open))
            .AddText(NotificationText.DigestTitle(items.Count))
            .AddText(NotificationText.DigestSummary(items));
        builder.AddButton(Button("Open Docket", NotificationActionKind.Open, reminderId: null, foreground: true));
        return builder;
    }

    private static ToastButton Button(string label, NotificationActionKind kind, Guid? reminderId, bool foreground)
    {
        var button = new ToastButton()
            .SetContent(label)
            .AddArgument(NotificationAction.ActionKey, NotificationAction.ValueOf(kind));
        if (reminderId is { } id)
            button.AddArgument(NotificationAction.ReminderKey, id.ToString());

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
