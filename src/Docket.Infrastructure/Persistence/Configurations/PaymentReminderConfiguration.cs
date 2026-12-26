using Docket.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Docket.Infrastructure.Persistence.Configurations;

internal sealed class PaymentReminderConfiguration : IEntityTypeConfiguration<PaymentReminder>
{
    public void Configure(EntityTypeBuilder<PaymentReminder> builder)
    {
        builder.ToTable("PaymentReminders");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Subject).IsRequired().HasMaxLength(998);
        builder.Property(r => r.SenderName).HasMaxLength(500);
        builder.Property(r => r.SenderEmail).HasMaxLength(320);
        builder.Property(r => r.OriginalEmailPath);
        builder.Property(r => r.ContentHash).HasMaxLength(64);
        builder.Property(r => r.MessageId).HasMaxLength(998);
        builder.Property(r => r.SupplierName).HasMaxLength(500);

        // List<string> is a primitive collection: stored as a JSON array in one TEXT column.
        builder.Property(r => r.Recipients).IsRequired();

        builder.Property(r => r.DueDate).IsRequired();
        builder.Property(r => r.ReminderDate).IsRequired();
        builder.Property(r => r.ReminderPreference).HasConversion<int>();
        builder.Property(r => r.Status).HasConversion<int>();
        builder.Property(r => r.Recurrence).HasConversion<int>().HasDefaultValue(RecurrenceType.None);
        builder.Property(r => r.MissedCount).HasDefaultValue(0);
        builder.Property(r => r.VatCustomerCode).HasMaxLength(200);
        builder.Property(r => r.VatCustomerName).HasMaxLength(800);
        builder.Property(r => r.VatPeriod).HasMaxLength(20);
        builder.Property(r => r.VatStatus).HasConversion<int>().HasDefaultValue(VatStatus.NotStarted);
        builder.Ignore(r => r.IsVat);

        builder.HasIndex(r => new { r.Status, r.DueDate });
        builder.HasIndex(r => r.ReminderDate);
        builder.HasIndex(r => r.ContentHash).IsUnique();
        builder.HasIndex(r => r.MessageId);
        // One VAT reminder per customer and period, archived ones included; this is also what the re-import checks.
        builder.HasIndex(r => new { r.VatPeriod, r.VatCustomerCode }).IsUnique().HasFilter("\"VatPeriod\" IS NOT NULL");

        builder.HasMany(r => r.Attachments)
            .WithOne()
            .HasForeignKey(a => a.PaymentReminderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(r => r.Occurrences)
            .WithOne()
            .HasForeignKey(o => o.PaymentReminderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(r => r.Notifications)
            .WithOne()
            .HasForeignKey(n => n.PaymentReminderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
