using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Docket.Infrastructure.Persistence;

/// <summary>
/// Stores <see cref="DateTime"/> as UTC and reads it back with Kind=Utc.
/// Unspecified-kind values are rejected so a local time can never be saved by accident.
/// </summary>
public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(v => ToUtc(v), v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => throw new InvalidOperationException("DateTime with Kind=Unspecified cannot be stored; use UTC."),
    };
}
