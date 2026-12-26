using Docket.Core.Appearance;
using Docket.Core.Entities;
using Docket.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Docket.Infrastructure.Persistence.Configurations;

internal sealed class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    public void Configure(EntityTypeBuilder<AppSettings> builder)
    {
        builder.ToTable("ApplicationSettings", t =>
            t.HasCheckConstraint("CK_ApplicationSettings_Singleton", "\"Id\" = 1"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.DefaultReminderPreference).HasConversion<int>();
        builder.Property(s => s.KeepNoticesOnScreen).HasDefaultValue(false);
        builder.Property(s => s.AutoBackupEnabled).HasDefaultValue(true);
        builder.Property(s => s.AutoBackupDay).HasConversion<int>().HasDefaultValue(DayOfWeek.Monday);
        builder.Property(s => s.VatWorkbookPath).HasMaxLength(1000);
        builder.Property(s => s.AccentId).HasMaxLength(32).IsRequired().HasDefaultValue(AccentPalette.DefaultId);
    }
}
