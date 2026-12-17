using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Import;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// M3 preview of the import: drop emails, see what was read. Registering (due date, reminder) arrives with the
/// registration screen in M4, which will call <see cref="IEmailImportService.CommitAsync"/>.
/// </summary>
public partial class ImportViewModel : PageViewModel
{
    private readonly IEmailImportService _import;
    private readonly ILogger<ImportViewModel> _logger;

    public ImportViewModel(IEmailImportService import, ILogger<ImportViewModel> logger)
    {
        _import = import;
        _logger = logger;
    }

    public override string Title => "Import email";

    public ObservableCollection<ImportResultViewModel> Results { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyHint))]
    [NotifyPropertyChangedFor(nameof(CanAcceptDrop))]
    private bool _isBusy;

    [ObservableProperty]
    private string _summary = string.Empty;

    public bool HasResults => Results.Count > 0;
    public bool ShowEmptyHint => !IsBusy && Results.Count == 0;

    /// <summary>True while a drop is being read; the view refuses further drops until it is done.</summary>
    public bool CanAcceptDrop => !IsBusy;

    /// <summary>
    /// Called from the Drop event. The first thing it does is start <see cref="IEmailImportService.PrepareAsync"/>, which
    /// copies the bytes before its first await: the data object belongs to Outlook and is only valid during the drop.
    /// A drop that arrives while another is being read is ignored.
    /// </summary>
    public async Task HandleDropAsync(DroppedData dropData)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        var previous = StagedItems();
        try
        {
            var prepare = _import.PrepareAsync(dropData); // synchronous part runs here, on the UI thread
            Summary = "Reading email…";

            IReadOnlyList<ImportItemResult> results;
            try
            {
                results = await prepare;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Import failed; {Staged} email(s) from the previous drop were on screen.", previous.Count);
                results = [ImportItemResult.Failed("(dropped item)", new ImportFailure(ImportErrorKind.Unexpected,
                    "Something unexpected went wrong while importing. Details were written to the log."))];
            }

            // Whatever was staged by the previous drop leaves the list now, so its folders must go too.
            await DiscardAsync(previous);
            ShowResults(results);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Reading the drop failed; {Staged} email(s) from the previous drop were on screen.", previous.Count);
            await DiscardAsync(previous);
            ShowResults([ImportItemResult.Failed("(dropped item)", new ImportFailure(ImportErrorKind.Unexpected,
                "Something unexpected went wrong while reading the dropped email. Details were written to the log."))]);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClearAsync()
    {
        if (IsBusy)
            return;

        await DiscardAsync(StagedItems());
        Results.Clear();
        Summary = string.Empty;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowEmptyHint));
    }

    private List<StagedEmail> StagedItems() => Results.Select(r => r.Result.Staged).OfType<StagedEmail>().ToList();

    private async Task DiscardAsync(IEnumerable<StagedEmail> staged)
    {
        foreach (var item in staged)
        {
            try
            {
                await _import.DiscardAsync(item);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Discarding staged import {ImportId} failed.", item.Id);
            }
        }
    }

    private void ShowResults(IReadOnlyList<ImportItemResult> results)
    {
        Results.Clear();
        foreach (var result in results)
            Results.Add(new ImportResultViewModel(result));

        var ready = results.Count(r => r.IsReady);
        Summary = results.Count switch
        {
            1 when ready == 1 => "1 email read.",
            _ => $"{ready} of {results.Count} emails read.",
        };
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowEmptyHint));
    }
}
