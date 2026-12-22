using Docket.Core.Entities;
using Docket.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Persistence;

public class DocketDbContext : DbContext
{
    public DocketDbContext(DbContextOptions<DocketDbContext> options)
        : base(options)
    {
    }

    public DbSet<PaymentReminder> PaymentReminders => Set<PaymentReminder>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<RecurrenceOccurrence> RecurrenceOccurrences => Set<RecurrenceOccurrence>();
    public DbSet<NotificationHistory> NotificationHistory => Set<NotificationHistory>();
    public DbSet<AppSettings> ApplicationSettings => Set<AppSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(DocketDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }
}
