using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Infrastructure.Import;
using Docket.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static Docket.IntegrationTests.Support.MsgFixtures;

namespace Docket.IntegrationTests.Import;

public sealed class EmailImportServiceTests : IAsyncLifetime
{
    private readonly TestEnvironment _env = new();
    private EmailImportService _service = null!;

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        _service = new EmailImportService(
            _env.Paths,
            _env.Get<IDbContextFactory<Docket.Infrastructure.Persistence.DocketDbContext>>(),
            new FixedClock(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero)),
            new Docket.Core.Reminders.ReminderChangeNotifier(),
            _env.Get<Microsoft.Extensions.Logging.ILoggerFactory>());
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private static ReminderRegistration Registration() =>
        new(new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 28), ReminderPreference.ThreeDaysBefore, "Acme", "Check PO");

    /// <summary>Puts bytes where the drop reader would have: Staging/{id}/original.msg.</summary>
    private string Stage(byte[] msg, Guid? id = null)
    {
        var directory = Path.Combine(_env.Paths.StagingDirectory, (id ?? Guid.NewGuid()).ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "original.msg");
        File.WriteAllBytes(path, msg);
        return path;
    }

    private async Task<ImportItemResult> PrepareAsync(byte[] msg, List<(ParsedEmail, string)>? batch = null)
    {
        var id = Guid.NewGuid();
        return await _service.PrepareFileAsync(id, "item.msg", Stage(msg, id), batch ?? [], CancellationToken.None);
    }

    private async Task<PaymentReminder> RegisterAsync(byte[] msg)
    {
        var result = await PrepareAsync(msg);
        Assert.True(result.IsReady, result.Failure?.Message);
        return await _service.CommitAsync(result.Staged!, Registration());
    }

    [Fact]
    public async Task Import_LogsIdentifyingFieldsButNeverTheBodyOrRecipients()
    {
        var capture = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(b => b.AddProvider(capture));
        var service = new EmailImportService(
            _env.Paths, _env.Get<IDbContextFactory<Docket.Infrastructure.Persistence.DocketDbContext>>(),
            new FixedClock(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero)), new Docket.Core.Reminders.ReminderChangeNotifier(), factory);
        var id = Guid.NewGuid();

        var result = await service.PrepareFileAsync(
            id, "item.msg", Stage(Create(subject: "Invoice 9001", body: "TOPSECRET-BODY-TEXT"), id), [], CancellationToken.None);
        await service.CommitAsync(result.Staged!, Registration());

        var log = string.Join("\n", capture.Lines);
        Assert.Contains("Invoice 9001", log);
        Assert.Contains("billing@acme.test", log);
        Assert.Contains("fixture-1@acme.test", log);
        Assert.DoesNotContain("TOPSECRET-BODY-TEXT", log);
        Assert.DoesNotContain("me@example.test", log); // recipients: count only

        // The same email again: the duplicate line identifies it and still carries no body.
        var again = await service.PrepareFileAsync(
            Guid.NewGuid(), "item.msg", Stage(Create(subject: "Invoice 9001", body: "TOPSECRET-BODY-TEXT-2")), [], CancellationToken.None);
        Assert.NotNull(again.Duplicate);
        Assert.Contains(capture.Lines, l => l.Contains("duplicate") && l.Contains("Invoice 9001"));
        Assert.DoesNotContain(capture.Lines, l => l.Contains("TOPSECRET"));
    }

    [Fact]
    public async Task Import_SubjectWithLineBreak_CannotForgeLogLines()
    {
        var capture = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(b => b.AddProvider(capture));
        var service = new EmailImportService(
            _env.Paths, _env.Get<IDbContextFactory<Docket.Infrastructure.Persistence.DocketDbContext>>(),
            new FixedClock(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero)), new Docket.Core.Reminders.ReminderChangeNotifier(), factory);
        var id = Guid.NewGuid();

        await service.PrepareFileAsync(id, "x.msg", Stage(Create(subject: "Real\r\n2026-12-17 [INF] forged"), id), [], CancellationToken.None);

        Assert.DoesNotContain(capture.Lines, l => l.Contains('\n') || l.Contains('\r'));
    }

    [Fact]
    public async Task Prepare_ValidEmail_IsReadyAndStillInStaging()
    {
        var result = await PrepareAsync(Create(attachments: [new Attach("a.pdf", [1, 2, 3])]));

        Assert.True(result.IsReady);
        Assert.Equal("Invoice 1001", result.Email!.Subject);
        Assert.Equal(64, result.Staged!.ContentHash.Length);
        Assert.True(File.Exists(Path.Combine(result.Staged.StagingDirectory, "original.msg")));
        Assert.True(File.Exists(Path.Combine(result.Staged.StagingDirectory, "attachments", "a.pdf")));
        await using var db = await _env.CreateContextAsync();
        Assert.Equal(0, await db.PaymentReminders.CountAsync()); // nothing is saved until Commit
    }

    [Fact]
    public async Task Prepare_NotAMsg_FailsWithUnreadableAndCleansStaging()
    {
        var path = Stage([1, 2, 3, 4, 5, 6, 7, 8]);

        var result = await _service.PrepareFileAsync(Guid.NewGuid(), "x.msg", path, [], CancellationToken.None);

        Assert.Equal(ImportErrorKind.UnreadableMessage, result.Failure!.Kind);
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
    }

    [Fact]
    public async Task Commit_ReadyEmail_MovesFilesAndWritesDatabaseRows()
    {
        var msg = Create(subject: "Invoice 7", attachments: [new Attach("a.pdf", [1, 2, 3]), new Attach("b.txt", [4])]);
        var result = await PrepareAsync(msg);
        var staging = result.Staged!.StagingDirectory;

        var reminder = await _service.CommitAsync(result.Staged, Registration());

        var directory = Path.Combine(_env.Paths.Root, "Emails", "2026", "12", reminder.Id.ToString("N"));
        Assert.Equal(msg, File.ReadAllBytes(Path.Combine(directory, "original.msg"))); // original untouched
        Assert.True(File.Exists(Path.Combine(directory, "attachments", "a.pdf")));
        Assert.False(Directory.Exists(staging));

        await using var db = await _env.CreateContextAsync();
        var saved = await db.PaymentReminders.Include(r => r.Attachments).SingleAsync();
        Assert.Equal("Invoice 7", saved.Subject);
        Assert.Equal($"Emails/2026/12/{reminder.Id:N}/original.msg", saved.OriginalEmailPath);
        Assert.Equal(new DateOnly(2026, 12, 31), saved.DueDate);
        Assert.Equal("Acme", saved.SupplierName);
        Assert.Equal("fixture-1@acme.test", saved.MessageId);
        Assert.Equal(["me@example.test", "accounts@example.test"], saved.Recipients);
        Assert.Equal(2, saved.Attachments.Count);
        Assert.All(saved.Attachments, a => Assert.True(File.Exists(Path.Combine(_env.Paths.Root, a.FilePath))));
        Assert.Equal(ReminderStatus.Pending, saved.Status);
    }

    [Fact]
    public async Task Prepare_SameEmailSavedAgain_IsDuplicateByContent()
    {
        var msg = Create();
        await RegisterAsync(msg);

        var again = await PrepareAsync(msg);

        Assert.Equal(DuplicateReason.SameContent, again.Duplicate!.Reason);
        Assert.NotNull(again.Duplicate.ExistingReminderId);
        Assert.Empty(Directory.GetDirectories(_env.Paths.StagingDirectory));
    }

    [Fact]
    public async Task Prepare_SameMessageIdDifferentBytes_IsDuplicateByMessageId()
    {
        // M1: the same email dragged twice produced different bytes.
        await RegisterAsync(Create(body: "first copy"));

        var again = await PrepareAsync(Create(body: "second copy, different bytes"));

        Assert.Equal(DuplicateReason.SameMessageId, again.Duplicate!.Reason);
    }

    [Fact]
    public async Task Prepare_NoMessageIdButSameSubjectSenderDate_IsDuplicateByKeyFields()
    {
        await RegisterAsync(Create(messageId: null, subject: "Invoice 55", body: "a"));

        var again = await PrepareAsync(Create(messageId: null, subject: "RE: invoice  55", body: "b"));

        Assert.Equal(DuplicateReason.SameSubjectSenderAndDate, again.Duplicate!.Reason);
    }

    [Fact]
    public async Task Prepare_SameSubjectDifferentDate_IsNotDuplicate()
    {
        await RegisterAsync(Create(messageId: "<a@x>", subject: "Invoice 55"));

        var other = await PrepareAsync(Create(messageId: "<b@x>", subject: "Invoice 55",
            receivedUtc: new DateTime(2026, 12, 2, 8, 30, 0, DateTimeKind.Utc)));

        Assert.True(other.IsReady);
    }

    [Fact]
    public async Task Prepare_TwoCopiesInOneDrop_SecondIsDuplicateOfFirst()
    {
        var batch = new List<(ParsedEmail, string)>();

        var first = await PrepareAsync(Create(body: "one"), batch);
        var second = await PrepareAsync(Create(body: "two"), batch);

        Assert.True(first.IsReady);
        Assert.Null(second.Duplicate!.ExistingReminderId);
    }

    [Fact]
    public async Task Commit_AlreadyRegisteredSinceStaging_ThrowsDuplicateAndKeepsStaging()
    {
        var one = await PrepareAsync(Create(body: "x"));
        var two = await PrepareAsync(Create(body: "y")); // not yet registered, so not a duplicate yet
        await _service.CommitAsync(one.Staged!, Registration());

        var ex = await Assert.ThrowsAsync<EmailImportException>(() => _service.CommitAsync(two.Staged!, Registration()));

        Assert.Equal(ImportErrorKind.Duplicate, ex.Kind);
        Assert.True(Directory.Exists(two.Staged!.StagingDirectory));
        await using var db = await _env.CreateContextAsync();
        Assert.Equal(1, await db.PaymentReminders.CountAsync());
    }

    [Fact]
    public async Task Commit_DatabaseFailure_RestoresFilesToStagingAndSavesNothing()
    {
        var result = await PrepareAsync(Create());
        // Force a database failure: a row with the same primary key already exists.
        await using (var db = await _env.CreateContextAsync())
        {
            var clash = ReminderFactory.Create();
            clash.Id = result.Staged!.Id;
            db.PaymentReminders.Add(clash);
            await db.SaveChangesAsync();
        }

        var ex = await Assert.ThrowsAsync<EmailImportException>(() => _service.CommitAsync(result.Staged!, Registration()));

        Assert.Equal(ImportErrorKind.StorageFailed, ex.Kind);
        Assert.True(File.Exists(Path.Combine(result.Staged!.StagingDirectory, "original.msg")));
        Assert.False(Directory.Exists(Path.Combine(_env.Paths.Root, "Emails", "2026")));
        await using var check = await _env.CreateContextAsync();
        Assert.Equal(1, await check.PaymentReminders.CountAsync()); // only the clashing row
        Assert.Equal(0, await check.Attachments.CountAsync());
    }

    [Fact]
    public async Task Commit_DefaultDueDate_Throws()
    {
        var result = await PrepareAsync(Create());

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CommitAsync(result.Staged!, Registration() with { DueDate = default }));
    }

    [Fact]
    public async Task Commit_StagingFolderGone_ThrowsStorageFailed()
    {
        var result = await PrepareAsync(Create());
        Directory.Delete(result.Staged!.StagingDirectory, recursive: true);

        var ex = await Assert.ThrowsAsync<EmailImportException>(() => _service.CommitAsync(result.Staged, Registration()));

        Assert.Equal(ImportErrorKind.StorageFailed, ex.Kind);
    }

    [Fact]
    public async Task Prepare_PayloadIsNotAnOleDataObject_FailsAsNotAnOutlookEmail()
    {
        var results = await _service.PrepareAsync(new DroppedData("plain text"));

        Assert.Equal(ImportErrorKind.NotAnOutlookEmail, Assert.Single(results).Failure!.Kind);
    }

    [Theory]
    [InlineData(0x80070070)]
    [InlineData(0x80070027)]
    public void IsDiskFull_ComAndIoExceptionsWithDiskFullCode_AreRecognised(uint hresult)
    {
        Assert.True(ImportErrors.IsDiskFull(new System.Runtime.InteropServices.COMException("x", unchecked((int)hresult))));
        Assert.True(ImportErrors.IsDiskFull(new IOException("x", unchecked((int)hresult))));
        Assert.False(ImportErrors.IsDiskFull(new IOException("x", unchecked((int)0x80070005))));
    }

    [Fact]
    public async Task Discard_StagedEmail_RemovesStagingFolder()
    {
        var result = await PrepareAsync(Create());

        await _service.DiscardAsync(result.Staged!);

        Assert.False(Directory.Exists(result.Staged!.StagingDirectory));
    }

    [Fact]
    public async Task CleanStaging_LeftoverFolders_AreRemoved()
    {
        Stage(Create());
        Stage(Create());

        await _service.CleanStagingAsync();

        Assert.Empty(Directory.GetDirectories(_env.Paths.StagingDirectory));
    }

    [Fact]
    public async Task Commit_LargeAttachments_StoresThemIntact()
    {
        var data = new byte[12 * 1024 * 1024];
        new Random(7).NextBytes(data);

        var reminder = await RegisterAsync(Create(attachments: [new Attach("scan.bin", data)]));

        var stored = Path.Combine(_env.Paths.Root, reminder.Attachments[0].FilePath);
        Assert.Equal(data, File.ReadAllBytes(stored));
        Assert.Equal(data.Length, reminder.Attachments[0].FileSize);
    }

    [Fact]
    public async Task PrepareFilesAsync_ChosenMsgFile_IsCopiedToStagingAndOriginalIsLeftAlone()
    {
        var bytes = Create(subject: "From disk");
        var source = Path.Combine(_env.Paths.Root, "chosen.msg");
        File.WriteAllBytes(source, bytes);

        var results = await _service.PrepareFilesAsync([source]);

        var result = Assert.Single(results);
        Assert.True(result.IsReady, result.Failure?.Message);
        Assert.Equal("From disk", result.Email!.Subject);
        Assert.Equal(bytes, File.ReadAllBytes(source));
        Assert.StartsWith(_env.Paths.StagingDirectory, result.Staged!.StagingDirectory);
    }

    [Fact]
    public async Task PrepareFilesAsync_NotAMsgFileOrMissing_ReportsFailurePerFile()
    {
        var text = Path.Combine(_env.Paths.Root, "note.txt");
        File.WriteAllText(text, "hi");
        var missing = Path.Combine(_env.Paths.Root, "gone.msg");

        var results = await _service.PrepareFilesAsync([text, missing]);

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.NotNull(r.Failure));
        Assert.Equal(ImportErrorKind.NotAnOutlookEmail, results[0].Failure!.Kind);
        Assert.Empty(Directory.GetDirectories(_env.Paths.StagingDirectory));
    }
}
