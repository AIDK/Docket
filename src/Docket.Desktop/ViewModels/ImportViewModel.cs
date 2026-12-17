using System.Collections.ObjectModel;
using System.Runtime.InteropServices.ComTypes;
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
    private bool _isBusy;

    [ObservableProperty]
    private string _summary = string.Empty;

    public bool HasResults => Results.Count > 0;
    public bool ShowEmptyHint => !IsBusy && Results.Count == 0;

    /// <summary>
    /// Called from the Drop event. The first thing it does is start <see cref="IEmailImportService.PrepareAsync"/>, which
    /// copies the bytes before its first await: the data object belongs to Outlook and is only valid during the drop.
    /// </summary>
    public async Task HandleDropAsync(IDataObject dropData)
    {
        var previous = Results.Select(r => r.Result.Staged).OfType<StagedEmail>().ToList();
        Task<IReadOnlyList<ImportItemResult>> prepare;
        try
        {
            prepare = _import.PrepareAsync(dropData); // synchronous part runs here, on the UI thread
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError("Reading the drop failed ({ExceptionType}).", ex.GetType().Name);
            ShowResults([ImportItemResult.Failed("(dropped item)", new ImportFailure(ImportErrorKind.Unexpected,
                "Something unexpected went wrong while reading the dropped email. Details were written to the log."))]);
            return;
        }

        IsBusy = true;
        Summary = "Reading email…";
        try
        {
            var results = await prepare;
            foreach (var staged in previous)
                await _import.DiscardAsync(staged);
            ShowResults(results);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError("Import failed ({ExceptionType}).", ex.GetType().Name);
            ShowResults([ImportItemResult.Failed("(dropped item)", new ImportFailure(ImportErrorKind.Unexpected,
                "Something unexpected went wrong while importing. Details were written to the log."))]);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClearAsync()
    {
        foreach (var staged in Results.Select(r => r.Result.Staged).OfType<StagedEmail>().ToList())
            await _import.DiscardAsync(staged);
        Results.Clear();
        Summary = string.Empty;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowEmptyHint));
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
