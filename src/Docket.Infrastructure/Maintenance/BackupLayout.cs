using System.Globalization;
using Docket.Core.Storage;

namespace Docket.Infrastructure.Maintenance;

/// <summary>Names and locations inside a backup. A backup is a folder: reminders.db plus an Emails folder.</summary>
internal static class BackupLayout
{
    public const string Prefix = "backup-";
    public const string AutomaticPrefix = "backup-auto-";
    public const string TimeFormat = "yyyyMMdd-HHmmss";
    public const string DatabaseFileName = "reminders.db";
    public const string EmailsFolderName = "Emails";
    public const string PendingRestoreFileName = "pending-restore.txt";
    public const string BeforeRestorePrefix = "before-restore-";
    public const string TemporaryPrefix = ".tmp-";
    public const int DefaultKeepCount = 10;

    private static readonly (string Prefix, bool Automatic)[] Prefixes = [(AutomaticPrefix, true), (Prefix, false)];

    public static string NameFor(bool automatic, DateTime createdUtc) =>
        (automatic ? AutomaticPrefix : Prefix) + createdUtc.ToString(TimeFormat, CultureInfo.InvariantCulture);

    /// <summary>True for exactly a before-restore folder name (the name comes from a file, so it must not point elsewhere).</summary>
    public static bool TryParseSafetyName(string name) =>
        name.StartsWith(BeforeRestorePrefix, StringComparison.Ordinal)
        && name.Length > BeforeRestorePrefix.Length
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && name == Path.GetFileName(name);

    public static string RestoreInProgressFile(DataPaths paths) => Path.Combine(paths.BackupsDirectory, "restore-in-progress.txt");

    public static string PendingRestoreFile(DataPaths paths) => Path.Combine(paths.BackupsDirectory, PendingRestoreFileName);

    /// <summary>True for a name that is exactly a backup folder name (no separators, so it cannot point outside Backups).</summary>
    public static bool TryParseName(string name, out DateTime createdUtc) => TryParseName(name, out createdUtc, out _);

    public static bool TryParseName(string name, out DateTime createdUtc, out bool automatic)
    {
        createdUtc = default;
        automatic = false;
        foreach (var (prefix, isAutomatic) in Prefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal)
                && DateTime.TryParseExact(name[prefix.Length..], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
                && name == NameFor(isAutomatic, parsed))
            {
                createdUtc = parsed;
                automatic = isAutomatic;
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="availableBytes"/> is enough to hold a copy of <paramref name="dataBytes"/> with some room to spare.</summary>
    public static bool HasRoomFor(long availableBytes, long dataBytes) => availableBytes >= dataBytes + dataBytes / 10 + 50L * 1024 * 1024;

    public static long FolderSize(string directory) =>
        Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);

    /// <param name="skipVanished">Backup of a live folder: entries that disappear mid-copy are skipped. A restore copies a quiet folder and must fail instead.</param>
    public static void CopyDirectory(string source, string target, CancellationToken cancellationToken, bool skipVanished = false)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: false);
            }
            catch (Exception ex) when (skipVanished && ex is FileNotFoundException or DirectoryNotFoundException)
            {
                // Moved or deleted by the app while the backup was running; the database snapshot may still list it.
            }
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            try
            {
                CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory)), cancellationToken, skipVanished);
            }
            catch (DirectoryNotFoundException) when (skipVanished)
            {
            }
        }
    }
}
