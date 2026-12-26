namespace Docket.Core.Vat;

/// <summary>The workbook cannot be used. The message is written for the person to read.</summary>
public sealed class VatWorkbookException : Exception
{
    public VatWorkbookException(string message) : base(message)
    {
    }

    public VatWorkbookException(string message, Exception inner) : base(message, inner)
    {
    }
}
