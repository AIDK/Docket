using Docket.Core.Entities;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Storage;
using Docket.Core.Vat;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Vat;

/// <summary>
/// Copies the VAT workbook into the data folder, reads the copy, and creates VAT reminders. The original file is only ever opened for reading
/// (sharing allowed, so it may be open in Excel). Logs period, counts and customer codes; never amounts (they are never read).
/// </summary>
public sealed class VatService : IVatService
{
    public const string CopyBaseName = "vat-workbook";
    private static readonly string[] AllowedExtensions = [".xlsm", ".xlsx"];

    private readonly IDbContextFactory<DocketDbContext> _dbFactory;
    private readonly IVatWorkbookReader _reader;
    private readonly DataPaths _paths;
    private readonly TimeProvider _clock;
    private readonly ReminderChangeNotifier _changes;
    private readonly ILogger<VatService> _logger;

    public VatService(IDbContextFactory<DocketDbContext> dbFactory, IVatWorkbookReader reader, DataPaths paths, TimeProvider clock, ReminderChangeNotifier changes, ILogger<VatService> logger)
    {
        _dbFactory = dbFactory;
        _reader = reader;
        _paths = paths;
        _clock = clock;
        _changes = changes;
        _logger = logger;
    }

    public async Task<VatImportPreview> ImportAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            throw new VatWorkbookException("Choose the VAT workbook in Settings first.");

        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new VatWorkbookException("The VAT workbook must be an Excel file (.xlsm or .xlsx).");

        var copy = await CopyAsync(sourcePath, extension, cancellationToken).ConfigureAwait(false);
        var data = await Task.Run(() => _reader.Read(copy), cancellationToken).ConfigureAwait(false);

        if (data.Customers.Count == 0)
        {
            _logger.LogInformation("VAT import: period {Period} has no customers ({Incomplete} incomplete row(s)).", data.Period, data.IncompleteRows);
            throw new VatWorkbookException($"No customers are listed for period {data.Period}. Check the period in the workbook, or that the schedule has been refreshed.");
        }

        HashSet<string> existing;
        await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
        {
            existing = [.. (await db.PaymentReminders.AsNoTracking()
                .Where(r => r.VatPeriod == data.Period && r.VatCustomerCode != null)
                .Select(r => r.VatCustomerCode!)
                .ToListAsync(cancellationToken).ConfigureAwait(false))];
        }

        var existingIgnoringCase = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        var fresh = data.Customers.Where(c => !existingIgnoringCase.Contains(c.Code)).ToList();
        _logger.LogInformation("VAT import: period {Period}, {Total} customer(s) in the workbook, {Existing} already have a reminder, {New} new, {Incomplete} incomplete row(s) skipped.",
            data.Period, data.Customers.Count, data.Customers.Count - fresh.Count, fresh.Count, data.IncompleteRows);
        return new VatImportPreview(data.Period, fresh, data.Customers.Count - fresh.Count, data.IncompleteRows);
    }

    public async Task<IReadOnlyList<PaymentReminder>> CreateRemindersAsync(
        string period, IReadOnlyList<VatReminderRequest> requests, ReminderPreference preference, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requests);
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_clock.GetUtcNow(), _clock.LocalTimeZone).DateTime);

        // Build and validate everything first, so one bad row creates nothing.
        var built = requests.Select(r => ReminderTransitions.CreateVat(new VatReminderInput(r.Code, r.Name, period, r.DueDate, preference), today, now)).ToList();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var trimmedPeriod = period.Trim();
        var existing = new HashSet<string>(
            await db.PaymentReminders.AsNoTracking().Where(r => r.VatPeriod == trimmedPeriod && r.VatCustomerCode != null)
                .Select(r => r.VatCustomerCode!).ToListAsync(cancellationToken).ConfigureAwait(false),
            StringComparer.OrdinalIgnoreCase);

        var created = new List<PaymentReminder>();
        foreach (var reminder in built)
        {
            if (existing.Add(reminder.VatCustomerCode!)) // also drops a code listed twice in the request
                created.Add(reminder);
            else
                _logger.LogInformation("VAT reminder for {Code} in period {Period} already exists; skipped.", reminder.VatCustomerCode, trimmedPeriod);
        }

        if (created.Count == 0)
            return created;

        db.PaymentReminders.AddRange(created);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _changes.NotifyChanged();
        foreach (var reminder in created)
            _logger.LogInformation("VAT reminder {ReminderId} created for {Code} {Name}, period {Period}, due {DueDate}.",
                reminder.Id, reminder.VatCustomerCode, reminder.VatCustomerName, reminder.VatPeriod, reminder.DueDate);
        return created;
    }

    /// <summary>Copies the original into the data folder through a temporary file, so a failed copy never replaces a good earlier copy.</summary>
    private async Task<string> CopyAsync(string sourcePath, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_paths.VatDirectory);
        var target = Path.Combine(_paths.VatDirectory, CopyBaseName + extension);
        var temp = Path.Combine(_paths.VatDirectory, $".{CopyBaseName}-{Guid.NewGuid():N}.tmp");
        try
        {
            // Read-only, sharing allowed: Excel may have the workbook open.
            await using (var from = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, useAsync: true))
            await using (var to = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await from.CopyToAsync(to, cancellationToken).ConfigureAwait(false);
            }

            foreach (var other in AllowedExtensions.Where(e => e != extension))
                File.Delete(Path.Combine(_paths.VatDirectory, CopyBaseName + other)); // only one copy is kept
            File.Move(temp, target, overwrite: true);
            _logger.LogInformation("VAT workbook {FileName} copied to the data folder ({Size} bytes).", Path.GetFileName(sourcePath), new FileInfo(target).Length);
            return target;
        }
        catch (FileNotFoundException ex)
        {
            _logger.LogWarning(ex, "VAT workbook {Path} not found.", sourcePath);
            throw new VatWorkbookException("The VAT workbook was not found. Choose it again in Settings.", ex);
        }
        catch (DirectoryNotFoundException ex)
        {
            _logger.LogWarning(ex, "VAT workbook folder of {Path} not found.", sourcePath);
            throw new VatWorkbookException("The folder of the VAT workbook was not found. Choose the workbook again in Settings.", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "VAT workbook {Path} could not be copied.", sourcePath);
            throw new VatWorkbookException("The VAT workbook could not be copied. Is it on a drive that is available, and do you have permission to read it?", ex);
        }
        finally
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A leftover temp file is harmless.
            }
        }
    }
}
