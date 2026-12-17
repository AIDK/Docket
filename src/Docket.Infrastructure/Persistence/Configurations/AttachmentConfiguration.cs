using Docket.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Docket.Infrastructure.Persistence.Configurations;

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("Attachments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.FileName).IsRequired().HasMaxLength(500);
        builder.Property(a => a.StoredFileName).IsRequired().HasMaxLength(255);
        builder.Property(a => a.FilePath).IsRequired();
        builder.Property(a => a.ContentType).HasMaxLength(255);
        builder.Property(a => a.ContentId).HasMaxLength(998);

        builder.HasIndex(a => a.PaymentReminderId);
        builder.HasIndex(a => new { a.PaymentReminderId, a.StoredFileName }).IsUnique();
    }
}
