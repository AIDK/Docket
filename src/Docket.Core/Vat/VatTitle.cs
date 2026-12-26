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

    /// <summary>The only status a reminder may move to from <paramref name="status"/>; null once VAT Captured.</summary>
    public static Entities.VatStatus? NextStatus(Entities.VatStatus status) => status switch
    {
        Entities.VatStatus.NotStarted => Entities.VatStatus.Received,
        Entities.VatStatus.Received => Entities.VatStatus.Captured,
        Entities.VatStatus.Captured => Entities.VatStatus.VatCaptured,
        _ => null,
    };

    /// <summary>The button label for the next step: "Mark as Received", "Mark as Captured", "Mark as VAT Captured"; null when none.</summary>
    public static string? ActionText(Entities.VatStatus status)
        => NextStatus(status) is { } next ? $"Mark as {StatusText(next)}" : null;
}
