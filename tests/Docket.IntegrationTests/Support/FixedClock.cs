namespace Docket.IntegrationTests.Support;

internal sealed class FixedClock : TimeProvider
{
    private DateTimeOffset _now;

    public FixedClock(DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        _now = now;
        LocalTimeZone = zone ?? TimeZoneInfo.Utc; // fixed, so tests do not depend on the machine's zone
    }

    public override TimeZoneInfo LocalTimeZone { get; }

    public void Advance(TimeSpan by) => _now += by;

    public override DateTimeOffset GetUtcNow() => _now;
}
