using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Vat;

namespace Docket.UnitTests.Reminders;

public class VatReminderTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);
    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    private static VatReminderInput Input(DateOnly? due = null, ReminderPreference preference = ReminderPreference.OnDueDate, string code = "A101", string name = "Arterial Enterprises (Pty) Ltd")
        => new(code, name, "202611", due ?? new DateOnly(2026, 12, 25), preference);

    private static PaymentReminder Vat(VatStatus status = VatStatus.NotStarted)
    {
        var r = ReminderTransitions.CreateVat(Input(), Today, Now);
        r.VatStatus = status;
        return r;
    }

    [Fact]
    public void CreateVat_ValidInput_BuildsTitleAndFields()
    {
        var r = ReminderTransitions.CreateVat(Input(preference: ReminderPreference.ThreeDaysBefore), Today, Now);

        Assert.Equal("(A101) Arterial Enterprises (Pty) Ltd", r.Subject);
        Assert.Equal("A101", r.VatCustomerCode);
        Assert.Equal("Arterial Enterprises (Pty) Ltd", r.VatCustomerName);
        Assert.Equal("202611", r.VatPeriod);
        Assert.True(r.IsVat);
        Assert.False(r.IsRecurring);
        Assert.Null(r.OriginalEmailPath);
        Assert.Equal(VatStatus.NotStarted, r.VatStatus);
        Assert.Equal(ReminderStatus.Pending, r.Status);
        Assert.Equal(new DateOnly(2026, 12, 22), r.ReminderDate);
    }

    [Fact]
    public void CreateVat_ReminderDateAlreadyPast_UsesToday()
    {
        var r = ReminderTransitions.CreateVat(Input(due: new DateOnly(2026, 12, 11), preference: ReminderPreference.SevenDaysBefore), Today, Now);

        Assert.Equal(Today, r.ReminderDate);
    }

    [Fact]
    public void CreateVat_NoDueDate_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.CreateVat(Input() with { DueDate = null }, Today, Now));

    [Fact]
    public void CreateVat_CustomPreference_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.CreateVat(Input(preference: ReminderPreference.Custom), Today, Now));

    [Theory]
    [InlineData("", "Name")]
    [InlineData("A1", " ")]
    public void CreateVat_MissingCodeOrName_Throws(string code, string name)
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.CreateVat(Input(code: code, name: name), Today, Now));

    [Theory]
    [InlineData(VatStatus.Received)]
    [InlineData(VatStatus.Captured)]
    public void Snooze_VatReminderWithAStatus_IsRefused(VatStatus status)
    {
        var r = Vat(status);
        var ex = Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.Snooze(r, Now.AddDays(1), Now));
        Assert.False(ex.RefusedByRule); // a quiet no-op for a stale notice: RefusedByRule would show a failure notice
        Assert.Null(r.SnoozedUntil);
    }

    [Fact]
    public void Snooze_VatReminderNotStarted_Works()
    {
        var r = Vat();
        ReminderTransitions.Snooze(r, Now.AddDays(1), Now);
        Assert.Equal(Now.AddDays(1), r.SnoozedUntil);
    }

    [Fact]
    public void AdvanceVat_Received_ClearsAnEarlierSnooze()
    {
        var r = Vat();
        ReminderTransitions.Snooze(r, Now.AddDays(1), Now);
        ReminderTransitions.AdvanceVat(r, VatStatus.Received, Now);
        Assert.Null(r.SnoozedUntil);
    }

    [Theory]
    [InlineData(VatStatus.NotStarted, VatStatus.Received, "Mark as Received")]
    [InlineData(VatStatus.Received, VatStatus.Captured, "Mark as Captured")]
    [InlineData(VatStatus.Captured, VatStatus.VatCaptured, "Mark as VAT Captured")]
    public void VatTitle_NextStatusAndActionText_OfferOnlyTheNextStep(VatStatus current, VatStatus next, string text)
    {
        Assert.Equal(next, VatTitle.NextStatus(current));
        Assert.Equal(text, VatTitle.ActionText(current));
        var r = Vat(current);
        ReminderTransitions.AdvanceVat(r, next, Now); // the offered step is always accepted
    }

    [Fact]
    public void VatTitle_NextStatusAndActionText_VatCaptured_HasNoNextStep()
    {
        Assert.Null(VatTitle.NextStatus(VatStatus.VatCaptured));
        Assert.Null(VatTitle.ActionText(VatStatus.VatCaptured));
    }

    [Fact]
    public void VatTitle_For_TrimsParts()
        => Assert.Equal("(A1) Acme", VatTitle.For(" A1 ", " Acme "));

    [Theory]
    [InlineData(VatStatus.NotStarted, VatStatus.Received)]
    [InlineData(VatStatus.Received, VatStatus.Captured)]
    public void AdvanceVat_NextStep_MovesForwardAndStaysPending(VatStatus from, VatStatus to)
    {
        var r = Vat(from);
        r.SnoozedUntil = Now.AddDays(1);

        ReminderTransitions.AdvanceVat(r, to, Now);

        Assert.Equal(to, r.VatStatus);
        Assert.Equal(ReminderStatus.Pending, r.Status);
        Assert.Null(r.SnoozedUntil);
    }

    [Fact]
    public void AdvanceVat_VatCaptured_ArchivesAtOnce()
    {
        var r = Vat(VatStatus.Captured);

        ReminderTransitions.AdvanceVat(r, VatStatus.VatCaptured, Now);

        Assert.Equal(VatStatus.VatCaptured, r.VatStatus);
        Assert.Equal(ReminderStatus.Cancelled, r.Status);
        Assert.Equal(Now, r.ArchivedDate);
    }

    [Fact]
    public void Restore_VatCapturedReminder_ComesBackPendingNotPaid()
    {
        var r = Vat(VatStatus.Captured);
        ReminderTransitions.AdvanceVat(r, VatStatus.VatCaptured, Now);

        ReminderTransitions.Restore(r, Now, Today);

        Assert.Equal(ReminderStatus.Pending, r.Status);
        Assert.Equal(VatStatus.VatCaptured, r.VatStatus);
        Assert.Null(r.CompletedDate);
        Assert.Null(Latest(r, new DateTime(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc))); // still silent
    }

    [Theory]
    [InlineData(VatStatus.Received, VatStatus.NotStarted)]
    [InlineData(VatStatus.Captured, VatStatus.Received)]
    [InlineData(VatStatus.Received, VatStatus.Received)]
    [InlineData(VatStatus.NotStarted, VatStatus.Captured)]
    [InlineData(VatStatus.NotStarted, VatStatus.VatCaptured)]
    [InlineData(VatStatus.Received, VatStatus.VatCaptured)]
    public void AdvanceVat_BackwardsSameOrSkipping_Throws(VatStatus from, VatStatus to)
    {
        var r = Vat(from);

        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.AdvanceVat(r, to, Now));
        Assert.Equal(from, r.VatStatus);
    }

    [Fact]
    public void AdvanceVat_NotAVatReminder_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.AdvanceVat(new PaymentReminder { Subject = "x" }, VatStatus.Received, Now));

    [Fact]
    public void AdvanceVat_ArchivedReminder_Throws()
    {
        var r = Vat();
        ReminderTransitions.Archive(r, Now);

        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.AdvanceVat(r, VatStatus.Received, Now));
    }

    [Fact]
    public void MarkPaid_VatReminder_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.MarkPaid(Vat(), Now));

    [Fact]
    public void Edit_VatReminder_ChangesDueDateAndNotesButKeepsSupplierEmpty()
    {
        var r = Vat();

        ReminderTransitions.Edit(r, new ReminderInput(new DateOnly(2026, 12, 30), ReminderPreference.OneDayBefore, null, "ignored", "call them"), Today, Now);

        Assert.Equal(new DateOnly(2026, 12, 30), r.DueDate);
        Assert.Equal(new DateOnly(2026, 12, 29), r.ReminderDate);
        Assert.Equal("call them", r.Notes);
        Assert.Null(r.SupplierName);
        Assert.Equal("(A101) Arterial Enterprises (Pty) Ltd", r.Subject);
    }

    [Fact]
    public void IsLongOverdue_VatReminder_IsFalse()
    {
        var r = Vat();

        Assert.False(ReminderRules.IsLongOverdue(r, Today.AddDays(400), 30));
    }

    // Notifications

    private static PlannedNotification? Latest(PaymentReminder r, DateTime nowUtc)
        => NotificationPlanner.LatestDue(r, nowUtc, TimeZoneInfo.Utc, new TimeOnly(9, 0), 30);

    [Fact]
    public void LatestDue_VatNotStarted_NotifiesOnTheReminderDate()
    {
        var r = Vat();

        Assert.NotNull(Latest(r, new DateTime(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData(VatStatus.Received)]
    [InlineData(VatStatus.Captured)]
    [InlineData(VatStatus.VatCaptured)]
    public void LatestDue_VatStarted_NeverNotifies(VatStatus status)
    {
        var r = Vat(status);

        Assert.Null(Latest(r, new DateTime(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc)));
        Assert.Null(Latest(r, new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void LatestDue_VatMuchLaterOverdue_KeepsDailyOverdueNotices()
    {
        var r = Vat();

        var result = Latest(r, new DateTime(2027, 3, 1, 9, 0, 0, DateTimeKind.Utc));

        Assert.NotNull(result);
        Assert.Equal(NotificationType.Overdue, result.Type);
    }

    [Fact]
    public void NotificationText_Title_VatReminder()
        => Assert.Equal("VAT reminder", NotificationText.Title(new NotificationItem(Guid.NewGuid(), NotificationType.Reminder, "(A1) Acme", null, Today, 0, IsVat: true)));

    [Fact]
    public void Validate_VatWorkbookPathTooLong_IsRejected()
    {
        var errors = SettingsValidator.Validate(new AppSettings { VatWorkbookPath = new string('x', SettingsValidator.MaxPathLength + 1) });

        Assert.Contains(errors, e => e.Contains("VAT workbook path"));
    }
}
