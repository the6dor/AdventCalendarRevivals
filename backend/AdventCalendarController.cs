using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Roblox.Exceptions;
using Roblox.Models.Staff;
using Roblox.Services;
using Roblox.Website.Filters;

namespace Roblox.Website.Controllers;

public class SetAdventDayRequest
{
    public long robux { get; set; }
    public long? assetId { get; set; }
}

[ApiController]
public class AdventCalendarController : ControllerBase
{
    /// <summary>
    /// The calendar for the signed-in player. Staff who manage rewards may pass ?asOf=2026-12-09 to preview
    /// how it looks on another day; that view is read-only (claiming always uses the real date).
    /// </summary>
    [HttpGet("/apisite/advent/v1/calendar")]
    public async Task<AdventCalendarView> Get([FromQuery] string? asOf)
    {
        var userId = safeUserSession.userId;
        var now = DateTime.UtcNow;
        var preview = false;
        if (!string.IsNullOrEmpty(asOf) && (StaffFilter.IsOwner(userId) || (await StaffFilter.GetPermissions(userId)).Contains(Access.ManagePromocodes)) &&
            DateTime.TryParseExact(asOf, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date))
        {
            now = date.AddHours(12);
            preview = true;
        }
        using var advent = new AdventCalendarService();
        return await advent.Get(userId, now, preview);
    }

    [HttpPost("/apisite/advent/v1/claim")]
    public async Task<AdventClaimResult> Claim()
    {
        var userId = safeUserSession.userId;
        await services.cooldown.CooldownCheck("AdventClaim:" + userId, TimeSpan.FromSeconds(2));
        using var advent = new AdventCalendarService();
        try { return await advent.Claim(userId, DateTime.UtcNow); }
        catch (AdventException e) { throw new BadRequestException(1, e.Message); }
    }

    // ---------- admin panel (same permission as promo codes: both hand out free Robux and items) ----------

    [HttpGet("/admin-api/api/advent"), StaffFilter(Access.ManagePromocodes)]
    public async Task<dynamic> List([FromQuery] int? year)
    {
        var y = year ?? DateTime.UtcNow.Year;
        using var advent = new AdventCalendarService();
        return new { year = y, today = AdventCalendarService.DayOf(DateTime.UtcNow), days = await advent.ListDays(y) };
    }

    [HttpPost("/admin-api/api/advent/{year:int}/{day:int}"), StaffFilter(Access.ManagePromocodes)]
    public async Task Set(int year, int day, [FromBody] SetAdventDayRequest request)
    {
        using var advent = new AdventCalendarService();
        try { await advent.SetDay(year, day, request.robux, request.assetId, safeUserSession.userId); }
        catch (AdventException e) { throw new BadRequestException(1, e.Message); }
    }

    [HttpPost("/admin-api/api/advent/{year:int}/{day:int}/clear"), StaffFilter(Access.ManagePromocodes)]
    public async Task Clear(int year, int day)
    {
        using var advent = new AdventCalendarService();
        try { await advent.ClearDay(year, day); }
        catch (AdventException e) { throw new BadRequestException(1, e.Message); }
    }
}
