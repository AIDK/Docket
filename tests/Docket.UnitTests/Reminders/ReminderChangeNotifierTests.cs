using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public class ReminderChangeNotifierTests
{
    [Fact]
    public void NotifyChanged_OneSubscriberThrows_OthersStillRunAndNothingPropagates()
    {
        var notifier = new ReminderChangeNotifier();
        var calls = 0;
        notifier.Changed += (_, _) => throw new InvalidOperationException("boom");
        notifier.Changed += (_, _) => calls++;

        notifier.NotifyChanged();

        Assert.Equal(1, calls);
    }

    [Fact]
    public void NotifyChanged_NoSubscribers_DoesNothing()
        => new ReminderChangeNotifier().NotifyChanged();
}
