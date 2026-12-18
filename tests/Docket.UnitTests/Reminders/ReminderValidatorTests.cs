using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class ReminderValidatorTests
{
    private static readonly DateOnly Due = new(2026, 12, 31);

    private static ReminderInput Valid() => new(Due, ReminderPreference.OnDueDate, null, "Acme", "note");

    [Fact]
    public void Validate_ValidInput_HasNoErrors()
        => Assert.Empty(ReminderValidator.Validate(Valid()));

    [Fact]
    public void Validate_MissingDueDate_ReportsIt()
        => Assert.Contains("due date", Assert.Single(ReminderValidator.Validate(Valid() with { DueDate = null })));

    [Fact]
    public void Validate_CustomWithoutDate_ReportsIt()
        => Assert.Single(ReminderValidator.Validate(Valid() with { Preference = ReminderPreference.Custom }));

    [Fact]
    public void Validate_CustomAfterDueDate_ReportsIt()
        => Assert.Contains("after the due date", Assert.Single(ReminderValidator.Validate(Valid() with
        {
            Preference = ReminderPreference.Custom,
            CustomReminderDate = Due.AddDays(1),
        })));

    [Fact]
    public void Validate_CustomOnDueDate_IsValid()
        => Assert.Empty(ReminderValidator.Validate(Valid() with { Preference = ReminderPreference.Custom, CustomReminderDate = Due }));

    [Fact]
    public void Validate_UnknownPreference_ReportsIt()
        => Assert.Single(ReminderValidator.Validate(Valid() with { Preference = (ReminderPreference)42 }));

    [Fact]
    public void Validate_SupplierAndNotesTooLong_ReportsBoth()
        => Assert.Equal(2, ReminderValidator.Validate(Valid() with
        {
            SupplierName = new string('a', ReminderValidator.MaxSupplierLength + 1),
            Notes = new string('b', ReminderValidator.MaxNotesLength + 1),
        }).Count);

    [Fact]
    public void Validate_SupplierAtLimit_IsValid()
        => Assert.Empty(ReminderValidator.Validate(Valid() with { SupplierName = new string('a', ReminderValidator.MaxSupplierLength) }));
}
