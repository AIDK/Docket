using Docket.Core.Entities;
using Docket.Core.Reminders;
using Docket.Infrastructure.Maintenance;
using Docket.Infrastructure.Persistence;
using Docket.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Maintenance;

public sealed class DataResetServiceTests : IAsyncLifetime
{
    private readonly TestEnvironment _env = new();
    private readonly ReminderChangeNotifier _changes = new();
    private DataResetService _service = null!;

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        _service = new DataResetService(_env.Get<IDbContextFactory<DocketDbContext>>(), _env.Paths, _changes, NullLogger<DataResetService>.Instance);
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    [Fact]
    public async Task ResetAsync_WithRemindersAndFiles_RemovesRowsAndFoldersButKeepsSettingsAndLogs()
    {
        var reminder = ReminderFactory.Create();
        reminder.Attachments.Add(new Attachment
        {
            Id = Guid.NewGuid(), PaymentReminderId = reminder.Id, FileName = "a.pdf", StoredFileName = "a.pdf",
            FilePath = "Emails/2026/12/x/a.pdf", FileSize = 1, CreatedDate = reminder.CreatedDate,
        });
        reminder.Notifications.Add(new NotificationHistory { Id = Guid.NewGuid(), PaymentReminderId = reminder.Id, ScheduledDate = DateTime.UtcNow, Status = NotificationStatus.Sent });
        await using (var db = await _env.CreateContextAsync())
        {
            db.PaymentReminders.Add(reminder);
            await db.SaveChangesAsync();
        }

        var emailFolder = Path.Combine(_env.Paths.EmailsDirectory, "2026", "12", "x");
        Directory.CreateDirectory(emailFolder);
        File.WriteAllText(Path.Combine(emailFolder, "original.msg"), "x");
        Directory.CreateDirectory(Path.Combine(_env.Paths.StagingDirectory, "s1"));
        Directory.CreateDirectory(Path.Combine(_env.Paths.OrphanedDirectory, "o1"));
        var logFile = Path.Combine(_env.Paths.LogsDirectory, "keep.log");
        File.WriteAllText(logFile, "log");
        var raised = 0;
        _changes.Changed += (_, _) => raised++;

        var result = await _service.ResetAsync();

        Assert.Equal(1, result.RemindersDeleted);
        Assert.Equal(0, result.FoldersNotRemoved);
        await using var check = await _env.CreateContextAsync();
        Assert.Empty(await check.PaymentReminders.ToListAsync());
        Assert.Empty(await check.Attachments.ToListAsync());
        Assert.Empty(await check.NotificationHistory.ToListAsync());
        Assert.Empty(Directory.GetFileSystemEntries(_env.Paths.EmailsDirectory));
        Assert.Empty(Directory.GetFileSystemEntries(_env.Paths.StagingDirectory));
        Assert.True(Directory.Exists(_env.Paths.EmailsDirectory));
        Assert.True(File.Exists(logFile));
        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task ResetAsync_WhenAlreadyEmpty_ReturnsZero()
    {
        var result = await _service.ResetAsync();
        Assert.Equal(0, result.RemindersDeleted);
    }

    [Fact]
    public void ResetService_IsRegisteredOnlyInDebugBuilds()
    {
        var registered = _env.Services.GetService(typeof(Docket.Core.Maintenance.IDataResetService)) is not null;
#if DEBUG
        Assert.True(registered);
#else
        Assert.False(registered); // a release build must not be able to wipe the data from Settings
#endif
    }
}
