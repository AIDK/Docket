using Docket.Core.Entities;
using Docket.IntegrationTests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Docket.IntegrationTests.Persistence;

public class DatabaseInitializerTests
{
    [Fact]
    public async Task InitializeAsync_FreshDirectory_CreatesFolderLayoutAndDatabase()
    {
        await using var env = new TestEnvironment();

        await env.InitializeDatabaseAsync();

        Assert.True(File.Exists(env.Paths.DatabaseFile));
        Assert.True(Directory.Exists(env.Paths.EmailsDirectory));
        Assert.True(Directory.Exists(env.Paths.BackupsDirectory));
        Assert.True(Directory.Exists(env.Paths.LogsDirectory));
    }

    [Fact]
    public async Task InitializeAsync_FreshDirectory_AppliesAllMigrations()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();

        await using var context = await env.CreateContextAsync();

        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.NotEmpty(await context.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task Model_MatchesLatestMigration_NoPendingModelChanges()
    {
        await using var env = new TestEnvironment();

        await using var context = await env.CreateContextAsync();

        // Fails when an entity changed but "dotnet ef migrations add" was not run.
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task InitializeAsync_CalledTwice_IsIdempotentAndKeepsData()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        await using (var context = await env.CreateContextAsync())
        {
            context.PaymentReminders.Add(ReminderFactory.Create());
            await context.SaveChangesAsync();
        }

        await env.InitializeDatabaseAsync();

        await using var check = await env.CreateContextAsync();
        Assert.Equal(1, await check.PaymentReminders.CountAsync());
    }

    [Fact]
    public async Task InitializeAsync_FreshDirectory_EnablesWalJournalMode()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();

        await using var context = await env.CreateContextAsync();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode;";
        var mode = (string?)await command.ExecuteScalarAsync();

        Assert.Equal("wal", mode);
    }

    [Fact]
    public async Task InitializeAsync_FreshDirectory_EnablesForeignKeysOnConnections()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();

        await using var context = await env.CreateContextAsync();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys;";

        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task BackupAsync_ExistingDatabaseWithData_WritesReadableCopy()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        await using (var context = await env.CreateContextAsync())
        {
            context.PaymentReminders.Add(ReminderFactory.Create());
            await context.SaveChangesAsync();
        }

        await using (var context = await env.CreateContextAsync())
        {
            await env.Get<Docket.Infrastructure.Persistence.DatabaseInitializer>().BackupAsync(context, "TestMigration", CancellationToken.None);
        }

        var backup = Assert.Single(Directory.GetFiles(env.Paths.BackupsDirectory, "pre-migration-*TestMigration.db"));
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Mode = SqliteOpenMode.ReadOnly }.ToString());
        await connection.OpenAsync();
        await using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM PaymentReminders;";
        Assert.Equal(1L, await count.ExecuteScalarAsync());
    }

    [Fact]
    public async Task InitializeAsync_DatabaseFileIsGarbage_ThrowsFriendlyException()
    {
        await using var env = new TestEnvironment();
        Directory.CreateDirectory(env.Paths.DatabaseDirectory);
        await File.WriteAllTextAsync(env.Paths.DatabaseFile, "this is not a sqlite database, just text padding " + new string('x', 4096));

        var ex = await Assert.ThrowsAsync<Docket.Infrastructure.Persistence.DatabaseInitializationException>(env.InitializeDatabaseAsync);

        Assert.Contains("could not open or update", ex.Message);
    }
}
