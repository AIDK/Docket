using Docket.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Docket.Infrastructure.Persistence.Configurations;

internal sealed class RecurrenceOccurrenceConfiguration : IEntityTypeConfiguration<RecurrenceOccurrence>
{
    public void Configure(EntityTypeBuilder<RecurrenceOccurrence> builder)
    {
        builder.ToTable("RecurrenceOccurrences");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.DueDate).IsRequired();
        builder.Property(o => o.Outcome).HasConversion<int>();

        builder.HasIndex(o => new { o.PaymentReminderId, o.DueDate });
    }
}
