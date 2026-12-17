using Docket.Core.Storage;
using Docket.Infrastructure;
using Docket.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Docket.IntegrationTests.Support;

/// <summary>A real data directory in the temp folder with the full infrastructure registered. Deleted on dispose.</summary>
internal sealed class TestEnvironment : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    public TestEnvironment()
    {
        Paths = new DataPaths(Path.Combine(Path.GetTempPath(), "docket-tests", Guid.NewGuid().ToString("N")));

        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddDocketInfrastructure(Paths);
        _provider = services.BuildServiceProvider();
    }

    public DataPaths Paths { get; }
    public IServiceProvider Services => _provider;

    public T Get<T>() where T : notnull => _provider.GetRequiredService<T>();

    public Task InitializeDatabaseAsync() => Get<DatabaseInitializer>().InitializeAsync();

    public async Task<DocketDbContext> CreateContextAsync()
        => await Get<Microsoft.EntityFrameworkCore.IDbContextFactory<DocketDbContext>>().CreateDbContextAsync();

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        SqliteConnection.ClearAllPools(); // release file handles so the folder can be deleted
        try
        {
            if (Directory.Exists(Paths.Root))
                Directory.Delete(Paths.Root, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: a leftover temp folder must not fail a test.
        }
    }
}
