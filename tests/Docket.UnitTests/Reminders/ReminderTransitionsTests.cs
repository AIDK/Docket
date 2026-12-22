using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class ReminderTransitionsTests
{
    private static readonly DateTime Now = new(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static PaymentReminder Pending() => new()
    {
        DueDate = new DateOnly(2026, 12, 31),
        ReminderDate = new DateOnly(2026, 12, 28),
        ReminderPreference = ReminderPreference.ThreeDaysBefore,
        ModifiedDate = Now.AddDays(-5),
    };

    [Fact]
    public void MarkPaid_Pending_SetsPaidAndCompletionDateAndClearsSnooze()
    {
        var reminder = Pending();
        reminder.SnoozedUntil = Now.AddDays(1);

        ReminderTransitions.MarkPaid(reminder, Now);

        Assert.Equal(ReminderStatus.Paid, reminder.Status);
        Assert.Equal(Now, reminder.CompletedDate);
        Assert.Null(reminder.SnoozedUntil);
        Assert.Equal(Now, reminder.ModifiedDate);
    }

    [Theory]
    [InlineData(ReminderStatus.Paid)]
    [InlineData(ReminderStatus.Cancelled)]
    public void MarkPaid_NotPending_Throws(ReminderStatus status)
    {
        var reminder = Pending();
        reminder.Status = status;
        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.MarkPaid(reminder, Now));
    }

    [Fact]
    public void Reopen_Paid_ReturnsToPendingAndClearsCompletionDate()
    {
        var reminder = Pending();
        ReminderTransitions.MarkPaid(reminder, Now);

        ReminderTransitions.Reopen(reminder, Now.AddHours(1));

        Assert.Equal(ReminderStatus.Pending, reminder.Status);
        Assert.Null(reminder.CompletedDate);
    }

    [Fact]
    public void Reopen_Pending_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.Reopen(Pending(), Now));

    [Fact]
    public void Archive_Pending_SetsCancelledAndArchivedDate()
    {
        var reminder = Pending();
        reminder.SnoozedUntil = Now.AddDays(2);

        ReminderTransitions.Archive(reminder, Now);

        Assert.Equal(ReminderStatus.Cancelled, reminder.Status);
        Assert.Equal(Now, reminder.ArchivedDate);
        Assert.Null(reminder.SnoozedUntil);
    }

    [Fact]
    public void Archive_AlreadyArchived_Throws()
    {
        var reminder = Pending();
        ReminderTransitions.Archive(reminder, Now);
        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.Archive(reminder, Now));
    }

    [Fact]
    public void Restore_ArchivedPending_ComesBackPending()
    {
        var reminder = Pending();
        ReminderTransitions.Archive(reminder, Now);

        ReminderTransitions.Restore(reminder, Now.AddDays(1), Today);

        Assert.Equal(ReminderStatus.Pending, reminder.Status);
        Assert.Null(reminder.ArchivedDate);
    }

    [Fact]
    public void Restore_ArchivedAfterPaid_ComesBackPaidWithItsCompletionDate()
    {
        var reminder = Pending();
        ReminderTransitions.MarkPaid(reminder, Now);
        ReminderTransitions.Archive(reminder, Now.AddDays(1));

        ReminderTransitions.Restore(reminder, Now.AddDays(2), Today);

        Assert.Equal(ReminderStatus.Paid, reminder.Status);
        Assert.Equal(Now, reminder.CompletedDate);
    }

    [Fact]
    public void Restore_NotArchived_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.Restore(Pending(), Now, Today));

    [Fact]
    public void Snooze_Pending_SetsSnoozedUntil()
    {
        var reminder = Pending();
        ReminderTransitions.Snooze(reminder, Now.AddDays(1), Now);
        Assert.Equal(Now.AddDays(1), reminder.SnoozedUntil);
    }

    [Fact]
    public void Snooze_UntilInThePast_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.Snooze(Pending(), Now, Now));

    [Fact]
    public void Snooze_Paid_Throws()
    {
        var reminder = Pending();
        ReminderTransitions.MarkPaid(reminder, Now);
        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.Snooze(reminder, Now.AddDays(1), Now));
    }

    [Fact]
    public void ClearSnooze_Snoozed_RemovesIt()
    {
        var reminder = Pending();
        ReminderTransitions.Snooze(reminder, Now.AddDays(1), Now);
        ReminderTransitions.ClearSnooze(reminder, Now);
        Assert.Null(reminder.SnoozedUntil);
    }

    [Fact]
    public void KeepOverdue_Pending_PostponesThePromptByTheConfiguredDays()
    {
        var reminder = Pending();
        ReminderTransitions.KeepOverdue(reminder, Today, 30, Now);
        Assert.Equal(Today.AddDays(30), reminder.OverduePromptSnoozedUntil);
    }

    [Fact]
    public void Edit_NewDueDateAndOffset_RecomputesReminderDateAndClearsSnoozeAndKeep()
    {
        var reminder = Pending();
        reminder.SnoozedUntil = Now.AddDays(1);
        reminder.OverduePromptSnoozedUntil = Today.AddDays(10);
        var input = new ReminderInput(new DateOnly(2027, 1, 20), ReminderPreference.SevenDaysBefore, null, "  Acme  ", " ");

        ReminderTransitions.Edit(reminder, input, Today, Now);

        Assert.Equal(new DateOnly(2027, 1, 20), reminder.DueDate);
        Assert.Equal(new DateOnly(2027, 1, 13), reminder.ReminderDate);
        Assert.Equal(ReminderPreference.SevenDaysBefore, reminder.ReminderPreference);
        Assert.Equal("Acme", reminder.SupplierName);
        Assert.Null(reminder.Notes);
        Assert.Null(reminder.SnoozedUntil);
        Assert.Null(reminder.OverduePromptSnoozedUntil);
        Assert.Equal(Now, reminder.ModifiedDate);
    }

    [Fact]
    public void Edit_SameDueDate_KeepsSnooze()
    {
        var reminder = Pending();
        reminder.SnoozedUntil = Now.AddDays(1);

        ReminderTransitions.Edit(reminder, new ReminderInput(reminder.DueDate, ReminderPreference.OnDueDate, null, null, "n"), Today, Now);

        Assert.Equal(Now.AddDays(1), reminder.SnoozedUntil);
        Assert.Equal("n", reminder.Notes);
    }

    [Fact]
    public void Edit_CustomDate_UsesIt()
    {
        var reminder = Pending();
        ReminderTransitions.Edit(reminder, new ReminderInput(reminder.DueDate, ReminderPreference.Custom, new DateOnly(2026, 12, 22), null, null), Today, Now);
        Assert.Equal(new DateOnly(2026, 12, 22), reminder.ReminderDate);
    }

    [Fact]
    public void Edit_OnlyNotesChanged_KeepsAReminderDateThatHasAlreadyPassed()
    {
        // Seven days before a date that is now only 3 days away: the stored date is in the past and has already fired.
        var reminder = Pending();
        reminder.DueDate = Today.AddDays(3);
        reminder.ReminderPreference = ReminderPreference.SevenDaysBefore;
        reminder.ReminderDate = Today.AddDays(-4);

        ReminderTransitions.Edit(reminder, new ReminderInput(reminder.DueDate, ReminderPreference.SevenDaysBefore, null, "S", "new note"), Today, Now);

        Assert.Equal(Today.AddDays(-4), reminder.ReminderDate);
        Assert.Equal("new note", reminder.Notes);
    }

    [Fact]
    public void Edit_PreferenceChanged_ResolvesTheReminderDateAgain()
    {
        var reminder = Pending();
        ReminderTransitions.Edit(reminder, new ReminderInput(reminder.DueDate, ReminderPreference.OnDueDate, null, null, null), Today, Now);
        Assert.Equal(reminder.DueDate, reminder.ReminderDate);
    }

    [Fact]
    public void Edit_CustomDateChanged_UsesTheNewDate()
    {
        var reminder = Pending();
        reminder.ReminderPreference = ReminderPreference.Custom;
        reminder.ReminderDate = new DateOnly(2026, 12, 20);

        ReminderTransitions.Edit(reminder, new ReminderInput(reminder.DueDate, ReminderPreference.Custom, new DateOnly(2026, 12, 25), null, null), Today, Now);

        Assert.Equal(new DateOnly(2026, 12, 25), reminder.ReminderDate);
    }

    [Fact]
    public void Edit_Archived_Throws()
    {
        var reminder = Pending();
        ReminderTransitions.Archive(reminder, Now);
        Assert.Throws<InvalidReminderOperationException>(() =>
            ReminderTransitions.Edit(reminder, new ReminderInput(reminder.DueDate, ReminderPreference.OnDueDate, null, null, null), Today, Now));
    }

    [Fact]
    public void Edit_InvalidInput_ThrowsAndLeavesReminderUnchanged()
    {
        var reminder = Pending();
        var before = reminder.DueDate;
        Assert.Throws<InvalidReminderOperationException>(() =>
            ReminderTransitions.Edit(reminder, new ReminderInput(null, ReminderPreference.OnDueDate, null, null, null), Today, Now));
        Assert.Equal(before, reminder.DueDate);
    }

    [Fact]
    public void Edit_PaidReminder_AllowedAndStaysPaid()
    {
        var reminder = Pending();
        ReminderTransitions.MarkPaid(reminder, Now);
        ReminderTransitions.Edit(reminder, new ReminderInput(reminder.DueDate, ReminderPreference.OnDueDate, null, "S", "note"), Today, Now);
        Assert.Equal(ReminderStatus.Paid, reminder.Status);
        Assert.Equal("note", reminder.Notes);
    }
}
