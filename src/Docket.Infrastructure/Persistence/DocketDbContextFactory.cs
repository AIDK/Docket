using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Docket.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef</c>, so migrations can be created without running the WPF app.</summary>
internal sealed class DocketDbContextFactory : IDesignTimeDbContextFactory<DocketDbContext>
{
    public DocketDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<DocketDbContext>()
            .UseSqlite("Data Source=design-time.db")
            .Options;
        return new DocketDbContext(options);
    }
}
