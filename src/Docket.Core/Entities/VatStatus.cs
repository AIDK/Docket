namespace Docket.Core.Entities;

/// <summary>
/// How far the person has got with a VAT reminder. Separate from the payment status, and forward-only:
/// <see cref="NotStarted"/> to <see cref="Received"/> to <see cref="Captured"/> to <see cref="VatCaptured"/>. Any step past
/// <see cref="NotStarted"/> ends the notices for the reminder; <see cref="VatCaptured"/> also archives it.
/// </summary>
public enum VatStatus
{
    NotStarted = 0,

    /// <summary>The information needed to start capturing was received from the customer.</summary>
    Received = 1,

    /// <summary>The received information was captured.</summary>
    Captured = 2,

    /// <summary>The VAT capturing in the workbook is complete.</summary>
    VatCaptured = 3,
}
