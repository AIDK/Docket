using Docket.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Docket.Infrastructure.Persistence.Configurations;

internal sealed class NotificationHistoryConfiguration : IEntityTypeConfiguration<NotificationHistory>
{
    public void Configure(EntityTypeBuilder<NotificationHistory> builder)
    {
        builder.ToTable("NotificationHistory");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();

        builder.Property(n => n.NotificationType).HasConversion<int>();
        builder.Property(n => n.Status).HasConversion<int>();
        builder.Property(n => n.ErrorMessage).HasMaxLength(2000);

        // Guard against sending the same notification twice.
        builder.HasIndex(n => new { n.PaymentReminderId, n.NotificationType, n.ScheduledDate }).IsUnique();
    }
}
