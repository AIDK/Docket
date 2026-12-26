using CommunityToolkit.Mvvm.ComponentModel;
using Docket.Core.Import;
using Docket.Core.Vat;

namespace Docket.Desktop.ViewModels;

/// <summary>One customer on the VAT review screen: code and name (read-only) and the due date the person types for it.</summary>
public sealed partial class VatRowViewModel : ObservableObject
{
    public VatRowViewModel(VatCustomer customer)
    {
        Code = customer.Code;
        Name = customer.Name;
        Display = SafeFileName.ForDisplay($"({customer.Code}) {customer.Name}");
    }

    public string Code { get; }
    public string Name { get; }

    /// <summary>"(A101) Arterial Enterprises (Pty) Ltd", cleaned for display.</summary>
    public string Display { get; }

    // DatePicker works with DateTime; only the date part is used.
    [ObservableProperty]
    private DateTime? _dueDate;
}
