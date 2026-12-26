using Docket.Core.Entities;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Vat;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Docket.Infrastructure.Vat;
using Docket.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using static Docket.IntegrationTests.Support.RollerFactory;
using static Docket.IntegrationTests.Support.VatWorkbookFixture;

namespace Docket.IntegrationTests.Vat;

public sealed class VatServiceTests : IAsyncLifetime
{
    // Thursday 10 December 2026.
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero));
    private readonly TestEnvironment _env = new();
    private readonly string _scratch = Path.Combine(Path.GetTempPath(), "docket-vat-src", Guid.NewGuid().ToString("N"));
    private VatService _vat = null!;
    private ReminderService _reminders = null!;

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        Directory.CreateDirectory(_scratch);
        var changes = new ReminderChangeNotifier();
        var factory = _env.Get<IDbContextFactory<DocketDbContext>>();
        _vat = new VatService(factory, new VatWorkbookReader(), _env.Paths, _clock, changes, NullLogger<VatService>.Instance);
        _reminders = new ReminderService(factory, _env.Get<ISettingsService>(), _env.Paths, _clock, changes, RollerFor(_env, _clock, changes), NullLogger<ReminderService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _env.DisposeAsync();
        if (Directory.Exists(_scratch))
            Directory.Delete(_scratch, recursive: true);
    }

    private string Workbook(IEnumerable<Row> rows, string period = "202611", string name = "VAT Module.xlsm")
        => Create(Path.Combine(_scratch, name), period, rows);

    private static VatReminderRequest Request(string code, string name, int day = 25) => new(code, name, new DateOnly(2026, 12, day));

    [Fact]
    public async Task ImportAsync_CopiesTheWorkbookIntoTheDataFolderAndReadsTheCopy()
    {
        var source = Workbook([new Row("A1", "Acme", "202611"), new Row("B2", "Beta", "202611")]);

        var preview = await _vat.ImportAsync(source);

        Assert.Equal("202611", preview.Period);
        Assert.Equal(["A1", "B2"], preview.NewCustomers.Select(c => c.Code));
        Assert.Equal(0, preview.AlreadyCreated);
        var copy = Path.Combine(_env.Paths.VatDirectory, "vat-workbook.xlsm");
        Assert.True(File.Exists(copy));
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(copy));
    }

    [Fact]
    public async Task ImportAsync_NeverChangesTheOriginal()
    {
        var source = Workbook([new Row("A1", "Acme", "202611")]);
        var before = File.ReadAllBytes(source);
        var stamp = File.GetLastWriteTimeUtc(source);

        await _vat.ImportAsync(source);

        Assert.Equal(before, File.ReadAllBytes(source));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(source));
    }

    [Fact]
    public async Task ImportAsync_OriginalOpenElsewhereWithSharing_StillWorks()
    {
        var source = Workbook([new Row("A1", "Acme", "202611")]);
        await using var holder = new FileStream(source, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        var preview = await _vat.ImportAsync(source);

        Assert.Single(preview.NewCustomers);
    }

    [Fact]
    public async Task ImportAsync_ChangedOriginal_ReplacesTheCopy()
    {
        var source = Workbook([new Row("A1", "Acme", "202611")]);
        await _vat.ImportAsync(source);
        Workbook([new Row("A1", "Acme", "202611"), new Row("Z9", "Zed", "202611")]);

        var preview = await _vat.ImportAsync(source);

        Assert.Equal(["A1", "Z9"], preview.NewCustomers.Select(c => c.Code));
        Assert.Single(Directory.GetFiles(_env.Paths.VatDirectory));
    }

    [Fact]
    public async Task ImportAsync_MissingFile_ThrowsAndKeepsEarlierCopy()
    {
        await _vat.ImportAsync(Workbook([new Row("A1", "Acme", "202611")]));

        var ex = await Assert.ThrowsAsync<VatWorkbookException>(() => _vat.ImportAsync(Path.Combine(_scratch, "gone.xlsm")));

        Assert.Contains("not found", ex.Message);
        Assert.True(File.Exists(Path.Combine(_env.Paths.VatDirectory, "vat-workbook.xlsm")));
    }

    [Fact]
    public async Task ImportAsync_NoPathOrWrongType_Throws()
    {
        await Assert.ThrowsAsync<VatWorkbookException>(() => _vat.ImportAsync(""));
        var text = Path.Combine(_scratch, "list.txt");
        File.WriteAllText(text, "x");
        await Assert.ThrowsAsync<VatWorkbookException>(() => _vat.ImportAsync(text));
    }

    [Fact]
    public async Task ImportAsync_NoCustomersForThePeriod_ThrowsWithPeriodInMessage()
    {
        var source = Workbook([new Row("A1", "Acme", "202610")]);

        var ex = await Assert.ThrowsAsync<VatWorkbookException>(() => _vat.ImportAsync(source));

        Assert.Contains("202611", ex.Message);
    }

    [Fact]
    public async Task ImportAsync_CustomersWithAReminderForThePeriod_AreSkippedArchivedOnesToo()
    {
        await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme"), Request("B2", "Beta")], ReminderPreference.OnDueDate);
        var archived = (await ListAllAsync()).Single(r => r.VatCustomerCode == "B2");
        await _reminders.ArchiveAsync([archived.Id]);
        var source = Workbook([new Row("A1", "Acme", "202611"), new Row("B2", "Beta", "202611"), new Row("C3", "Charlie", "202611")]);

        var preview = await _vat.ImportAsync(source);

        Assert.Equal(["C3"], preview.NewCustomers.Select(c => c.Code));
        Assert.Equal(2, preview.AlreadyCreated);
    }

    [Fact]
    public async Task ImportAsync_ReminderOfAnEarlierPeriod_DoesNotHideTheCustomer()
    {
        await _vat.CreateRemindersAsync("202610", [Request("A1", "Acme")], ReminderPreference.OnDueDate);
        var source = Workbook([new Row("A1", "Acme", "202611")]);

        var preview = await _vat.ImportAsync(source);

        Assert.Single(preview.NewCustomers);
        Assert.Equal(0, preview.AlreadyCreated);
    }

    [Fact]
    public async Task CreateRemindersAsync_StoresTitleFieldsAndDates()
    {
        var created = await _vat.CreateRemindersAsync("202611", [Request("A101", "Arterial Enterprises (Pty) Ltd", 25)], ReminderPreference.ThreeDaysBefore);

        var loaded = await _reminders.GetAsync(Assert.Single(created).Id);
        Assert.NotNull(loaded);
        Assert.Equal("(A101) Arterial Enterprises (Pty) Ltd", loaded.Subject);
        Assert.Equal("A101", loaded.VatCustomerCode);
        Assert.Equal("Arterial Enterprises (Pty) Ltd", loaded.VatCustomerName);
        Assert.Equal("202611", loaded.VatPeriod);
        Assert.Equal(VatStatus.NotStarted, loaded.VatStatus);
        Assert.Equal(new DateOnly(2026, 12, 25), loaded.DueDate);
        Assert.Equal(new DateOnly(2026, 12, 22), loaded.ReminderDate);
        Assert.Equal(ReminderPreference.ThreeDaysBefore, loaded.ReminderPreference);
        Assert.True(loaded.IsVat);
    }

    [Fact]
    public async Task CreateRemindersAsync_ExistingCustomerAndPeriod_IsSkippedNotDuplicated()
    {
        await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate);

        var second = await _vat.CreateRemindersAsync("202611", [Request("a1", "Acme"), Request("B2", "Beta")], ReminderPreference.OnDueDate);

        Assert.Equal(["B2"], second.Select(r => r.VatCustomerCode));
        Assert.Equal(2, (await ListAllAsync()).Count);
    }

    [Fact]
    public async Task CreateRemindersAsync_ARowWithoutDueDate_CreatesNothing()
    {
        var ex = await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _vat.CreateRemindersAsync(
            "202611", [Request("A1", "Acme"), new VatReminderRequest("B2", "Beta", null)], ReminderPreference.OnDueDate));

        Assert.Contains("(B2) Beta", ex.Message);
        Assert.Empty(await ListAllAsync());
    }

    [Fact]
    public async Task VatReminder_AppearsInAllRemindersList_WithItsFields()
    {
        await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate);

        var all = await _reminders.ListAsync(ReminderView.All);

        var item = Assert.Single(all);
        Assert.True(item.IsVat);
        Assert.Equal("A1", item.VatCustomerCode);
        Assert.Equal(VatStatus.NotStarted, item.VatStatus);
    }

    [Fact]
    public async Task SetVatStatusAsync_Received_PersistsAndKeepsReminderOpen()
    {
        var id = (await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate))[0].Id;

        await _reminders.SetVatStatusAsync(id, VatStatus.Received);

        var loaded = await _reminders.GetAsync(id);
        Assert.Equal(VatStatus.Received, loaded!.VatStatus);
        Assert.Equal(ReminderStatus.Pending, loaded.Status);
    }

    [Fact]
    public async Task SetVatStatusAsync_FullSequence_EndsArchived()
    {
        var id = (await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate))[0].Id;

        await _reminders.SetVatStatusAsync(id, VatStatus.Received);
        await _reminders.SetVatStatusAsync(id, VatStatus.Captured);
        await _reminders.SetVatStatusAsync(id, VatStatus.VatCaptured);

        var loaded = await _reminders.GetAsync(id);
        Assert.Equal(ReminderStatus.Cancelled, loaded!.Status);
        Assert.Equal(VatStatus.VatCaptured, loaded.VatStatus);
        Assert.Contains(await _reminders.ListAsync(ReminderView.Archive), r => r.Id == id);
        Assert.Empty(await _reminders.ListAsync(ReminderView.All));
    }

    [Fact]
    public async Task SetVatStatusAsync_Backwards_IsRefusedAndNothingChanges()
    {
        var id = (await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate))[0].Id;
        await _reminders.SetVatStatusAsync(id, VatStatus.Received);

        await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _reminders.SetVatStatusAsync(id, VatStatus.NotStarted));

        Assert.Equal(VatStatus.Received, (await _reminders.GetAsync(id))!.VatStatus);
    }

    [Fact]
    public async Task MarkPaidAsync_OnAVatReminder_IsRefused()
    {
        var id = (await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate))[0].Id;

        await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _reminders.MarkPaidAsync(id));
    }

    [Fact]
    public async Task DeleteAsync_ArchivedVatReminder_Deletes()
    {
        var id = (await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate))[0].Id;
        await _reminders.ArchiveAsync([id]);

        Assert.True(await _reminders.DeleteAsync(id));
        Assert.Null(await _reminders.GetAsync(id));
    }

    [Fact]
    public async Task EditAsync_VatReminder_ChangesDueDateAndNotes()
    {
        var id = (await _vat.CreateRemindersAsync("202611", [Request("A1", "Acme")], ReminderPreference.OnDueDate))[0].Id;

        await _reminders.EditAsync(id, new ReminderInput(new DateOnly(2026, 12, 29), ReminderPreference.OneDayBefore, null, null, "ask for statements"));

        var loaded = await _reminders.GetAsync(id);
        Assert.Equal(new DateOnly(2026, 12, 29), loaded!.DueDate);
        Assert.Equal("ask for statements", loaded.Notes);
        Assert.Equal("(A1) Acme", loaded.Subject);
    }

    [Fact]
    public async Task Settings_VatWorkbookPath_SurvivesASaveOfTheOtherSettings()
    {
        var settings = _env.Get<ISettingsService>();
        await settings.SetVatWorkbookPathAsync(@"C:\Docs\VAT Module.xlsm");

        var loaded = await settings.GetAsync();
        loaded.LongOverdueDays = 45;
        loaded.VatWorkbookPath = "something else"; // a form save must not change the path
        await settings.SaveAsync(loaded);

        var after = await settings.GetAsync();
        Assert.Equal(45, after.LongOverdueDays);
        Assert.Equal(@"C:\Docs\VAT Module.xlsm", after.VatWorkbookPath);

        await settings.SetVatWorkbookPathAsync("  ");
        Assert.Null((await settings.GetAsync()).VatWorkbookPath);
    }

    private async Task<IReadOnlyList<PaymentReminder>> ListAllAsync()
    {
        await using var db = await _env.CreateContextAsync();
        return await db.PaymentReminders.AsNoTracking().ToListAsync();
    }
}
