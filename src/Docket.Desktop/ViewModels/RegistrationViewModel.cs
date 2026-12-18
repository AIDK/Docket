using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// The registration screen for one imported email: the email's own details (read-only) beside what the person
/// enters. Saving registers it through <see cref="IEmailImportService.CommitAsync"/>; skipping discards the staged copy.
/// </summary>
public partial class RegistrationViewModel : ObservableObject
{
    private readonly IEmailImportService _import;
    private readonly TimeProvider _clock;
    private readonly ILogger _logger;
    private readonly StagedEmail _staged;
    private readonly CancellationToken _cancellationToken;

    public RegistrationViewModel(
        StagedEmail staged,
        string? supplierSuggestion,
        ReminderPreference defaultPreference,
        IEmailImportService import,
        TimeProvider clock,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        _staged = staged;
        _import = import;
        _clock = clock;
        _logger = logger;
        _cancellationToken = cancellationToken;

        var email = staged.Email;
        Subject = SafeFileName.ForDisplay(email.Subject);
        Sender = SafeFileName.ForDisplay(email.SenderName ?? email.SenderEmail ?? "Unknown sender");
        Received = ReminderText.Received(email.ReceivedUtc);
        Attachments = [.. email.Attachments.Select(a => SafeFileName.ForDisplay(a.IsInline ? $"{a.FileName} (inline)" : a.FileName))];

        Form = new ReminderFormViewModel(clock);
        Form.Reset(supplierSuggestion is null ? null : SafeFileName.ForDisplay(supplierSuggestion), defaultPreference);
    }

    public ReminderFormViewModel Form { get; }

    // Read-only information that came from the email.
    public string Subject { get; }
    public string Sender { get; }
    public string Received { get; }
    public IReadOnlyList<string> Attachments { get; }
    public bool HasAttachments => Attachments.Count > 0;

    public StagedEmail Staged => _staged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    private bool _isSaving;

    public bool CanEdit => !IsSaving;

    /// <summary>Raised when the registration is finished (saved, skipped or found to be a duplicate). Not raised for any other failed save.</summary>
    public event EventHandler<RegistrationOutcome>? Finished;

    /// <summary>The message shown when the email turned out to be a duplicate; the page lists it with this text.</summary>
    public string? DuplicateMessage { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving)
            return;

        var input = Form.TryBuildInput();
        if (input is null)
            return;

        IsSaving = true;
        try
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_clock.GetUtcNow(), _clock.LocalTimeZone).DateTime);
            var registration = new ReminderRegistration(
                input.DueDate!.Value,
                ReminderRules.ResolveReminderDate(input.DueDate.Value, input.Preference, input.CustomReminderDate, today),
                input.Preference,
                ReminderTransitions.Clean(input.SupplierName),
                ReminderTransitions.Clean(input.Notes));

            await _import.CommitAsync(_staged, registration, _cancellationToken);
            Finished?.Invoke(this, RegistrationOutcome.Saved);
        }
        catch (EmailImportException ex) when (ex.Kind == ImportErrorKind.Duplicate)
        {
            // Nothing can be saved for this email; the page lists it as a duplicate and moves on to the next.
            DuplicateMessage = ex.Message;
            Finished?.Invoke(this, RegistrationOutcome.Duplicate);
        }
        catch (EmailImportException ex)
        {
            Form.ErrorMessage = ex.Message; // the service has already logged the details
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Registering staged import {ImportId} failed unexpectedly.", _staged.Id);
            Form.ErrorMessage = "Something unexpected went wrong while saving. Details were written to the log.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void Skip()
    {
        if (!IsSaving)
            Finished?.Invoke(this, RegistrationOutcome.Skipped);
    }
}
