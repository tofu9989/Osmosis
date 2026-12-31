namespace Osmosis.Api;

/// <summary>Calendar days in the organisation's time zone (App:TimeZone), whatever the server's own zone is.</summary>
public class CompanyClock(TimeProvider clock, IConfiguration config)
{
    private readonly TimeZoneInfo zone =
        TimeZoneInfo.FindSystemTimeZoneById(config["App:TimeZone"] is { Length: > 0 } id ? id : "UTC");

    public DateTime UtcNow => clock.GetUtcNow().UtcDateTime;

    public DateOnly Today => ToLocalDate(UtcNow);

    public DateOnly ToLocalDate(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));

    public DateTime StartOfDayUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), zone);
}
