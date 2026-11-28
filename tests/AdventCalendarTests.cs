using System;
using Roblox.Services;
using Xunit;

namespace Roblox.Libraries.UnitTest;

public class AdventCalendarTests
{
    [Theory]
    [InlineData("2026-11-30T23:59:59", 0)]
    [InlineData("2026-12-01T00:00:00", 1)]
    [InlineData("2026-12-09T13:00:00", 9)]
    [InlineData("2026-12-25T23:59:59", 25)]
    [InlineData("2026-12-26T00:00:00", 0)]
    [InlineData("2027-01-05T10:00:00", 0)]
    public void DaysFollowUtcDateFromDecember1To25(string utc, int expected)
    {
        Assert.Equal(expected, AdventCalendarService.DayOf(DateTime.Parse(utc)));
    }

    [Fact]
    public void NextDayStartsAtUtcMidnight()
    {
        Assert.Equal(new DateTime(2026, 12, 10), AdventCalendarService.NextDayAt(new DateTime(2026, 12, 9, 22, 30, 0)));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(10000001, null)]
    [InlineData(5, 7L)]
    public async System.Threading.Tasks.Task InvalidRewardsAreRejectedBeforeDatabaseAccess(long robux, long? assetId)
    {
        using var advent = new AdventCalendarService();
        await Assert.ThrowsAsync<AdventException>(() => advent.SetDay(2026, 1, robux, assetId, 1));
        await Assert.ThrowsAsync<AdventException>(() => advent.SetDay(2026, 26, 25, null, 1));
    }
}
