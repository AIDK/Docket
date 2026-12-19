using System.Globalization;
using Docket.Core.Maintenance;

namespace Docket.Desktop.ViewModels;

/// <summary>A backup as listed in Settings: local time and size.</summary>
public sealed class BackupItem
{
    public BackupItem(BackupInfo info)
    {
        Name = info.Name;
        Display = info.CreatedUtc.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture)
            + " (" + (info.IsAutomatic ? "automatic, " : string.Empty) + FormatSize(info.SizeBytes) + ")";
        IsAutomatic = info.IsAutomatic;
        CreatedLocal = info.CreatedUtc.ToLocalTime();
    }

    public string Name { get; }

    public bool IsAutomatic { get; }

    public DateTime CreatedLocal { get; }

    public string Display { get; }

    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 * 1024 => $"{Math.Max(1, bytes / 1024)} KB",
        < 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024):0.#} MB",
        _ => $"{bytes / (1024.0 * 1024 * 1024):0.##} GB",
    };

    public override string ToString() => Display;
}
