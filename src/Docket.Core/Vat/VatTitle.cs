namespace Docket.Core.Vat;

/// <summary>The title of a VAT reminder.</summary>
public static class VatTitle
{
    /// <summary>For example "(A101) Arterial Enterprises (Pty) Ltd".</summary>
    public static string For(string code, string name) => $"({code.Trim()}) {name.Trim()}";

    public static string StatusText(Entities.VatStatus status) => status switch
    {
        Entities.VatStatus.NotStarted => "Not started",
        Entities.VatStatus.Received => "Received",
        Entities.VatStatus.Captured => "Captured",
        Entities.VatStatus.VatCaptured => "VAT Captured",
        _ => status.ToString(),
    };
}
