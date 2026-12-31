using Microsoft.Extensions.Configuration;

namespace Osmosis.Api.Tests;

public class CompanyClockTests
{
    [Fact]
    public void Days_FollowTheConfiguredTimeZone()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection([new("App:TimeZone", "Asia/Bangkok")]).Build();
        var clock = new CompanyClock(new FixedTime(new(2026, 1, 1, 18, 0, 0, TimeSpan.Zero)), config);

        Assert.Equal(new DateOnly(2026, 1, 2), clock.Today);
        Assert.Equal(new DateTime(2026, 1, 1, 17, 0, 0, DateTimeKind.Utc), clock.StartOfDayUtc(clock.Today));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}