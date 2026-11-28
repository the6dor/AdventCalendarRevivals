using Dapper;
using Roblox.Models.Assets;
using Roblox.Models.Economy;
using Roblox.Models.Users;

namespace Roblox.Services;

public class AdventException : Exception
{
    public AdventException(string message) : base(message) { }
}

public class AdventItem
{
    public long id { get; set; }
    public string name { get; set; } = "";
}

public class AdventDayView
{
    public int day { get; set; }
    /// <summary>claimed, other (claimed on the player's other account), today, missed or locked</summary>
    public string state { get; set; } = "locked";
    /// <summary>Only filled for days this player claimed, so upcoming rewards stay secret.</summary>
    public long robux { get; set; }
    public AdventItem? item { get; set; }
}

public class AdventCalendarView
{
    public bool active { get; set; }
    public int year { get; set; }
    public int today { get; set; }
    /// <summary>Whether staff have set today's reward yet.</summary>
    public bool todayReady { get; set; }
    public DateTime nextDayAt { get; set; }
    public bool preview { get; set; }
    public List<AdventDayView> days { get; set; } = new();
}

public class AdventClaimResult
{
    public int day { get; set; }
    public long robux { get; set; }
    public AdventItem? item { get; set; }
    /// <summary>The reward was an item the player already owned, so nothing was added.</summary>
    public bool alreadyOwned { get; set; }
}

public class AdventDayConfig
{
    public int day { get; set; }
    public long robux { get; set; }
    public long? assetId { get; set; }
    public string? assetName { get; set; }
    public int claims { get; set; }
}

public class AdventCalendarService : ServiceBase
{
    private class ClaimRow
    {
        public int day { get; set; }
        public long userId { get; set; }
        public long robux { get; set; }
        public long? assetId { get; set; }
        public string? name { get; set; }
    }

    public const int LastDay = 25;

    /// <summary>The open calendar day (1-25) for a UTC time, or 0 outside December 1-25. Days change at midnight UTC.</summary>
    public static int DayOf(DateTime utc) => utc.Month == 12 && utc.Day <= LastDay ? utc.Day : 0;

    public static DateTime NextDayAt(DateTime utc) => utc.Date.AddDays(1);

    /// <summary>
    /// Players with the same claim key share one gift per day. By default every account is on its own.
    /// To make a main and its alts share one gift, return something they have in common, e.g. a linked Discord id:
    ///   var discordId = await db.QuerySingleOrDefaultAsync&lt;string&gt;("SELECT discord_id FROM user_discord_link WHERE user_id = :userId", new { userId });
    ///   return discordId ?? "u" + userId;
    /// </summary>
    private Task<string> ClaimKey(long userId) => Task.FromResult("u" + userId);

    /// <summary>Calendar as the player sees it at "now". Rewards are only revealed for days they claimed.</summary>
    public async Task<AdventCalendarView> Get(long userId, DateTime now, bool preview = false)
    {
        var view = new AdventCalendarView { year = now.Year, today = DayOf(now), nextDayAt = NextDayAt(now), preview = preview };
        view.active = view.today > 0;
        if (!view.active) return view;

        var key = await ClaimKey(userId);
        var claims = (await db.QueryAsync<ClaimRow>(
            "SELECT c.day, c.user_id AS userId, c.robux, c.asset_id AS assetId, a.name FROM advent_claim c LEFT JOIN asset a ON a.id = c.asset_id " +
            "WHERE c.year = :year AND (c.user_id = :userId OR c.claim_key = :key)", new { year = view.year, userId, key })).ToList();
        view.todayReady = await db.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM advent_day WHERE year = :year AND day = :day)", new { year = view.year, day = view.today });

        for (var d = 1; d <= LastDay; d++)
        {
            var mine = claims.FirstOrDefault(c => c.day == d && c.userId == userId);
            var day = new AdventDayView { day = d };
            if (mine != null)
            {
                day.state = "claimed";
                day.robux = mine.robux;
                if (mine.assetId.HasValue) day.item = new AdventItem { id = mine.assetId.Value, name = mine.name ?? "" };
            }
            else if (claims.Any(c => c.day == d)) day.state = "other";
            else day.state = d < view.today ? "missed" : d == view.today ? "today" : "locked";
            view.days.Add(day);
        }
        return view;
    }

    public async Task<AdventClaimResult> Claim(long userId, DateTime now)
    {
        var year = now.Year;
        var day = DayOf(now);
        if (day == 0) throw new AdventException("The advent calendar is closed. It runs from December 1 to 25.");
        var key = await ClaimKey(userId);

        using var economyLockService = ServiceProvider.GetOrCreate<EconomyService>();
        await using var economyLock = await economyLockService.AcquireEconomyLock(CreatorType.User, userId);
        return await InTransaction(async _ =>
        {
            // One claim per Discord account per day: serialize a main and its alt claiming at the same moment.
            await db.ExecuteAsync("SELECT pg_advisory_xact_lock(hashtext('advent:' || :key))", new { key });
            if (await db.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM advent_claim WHERE year = :year AND day = :day AND (user_id = :userId OR claim_key = :key))",
                    new { year, day, userId, key }))
                throw new AdventException("Today's gift has already been opened on this account or your other account.");
            var reward = await db.QuerySingleOrDefaultAsync<ClaimRow>(
                "SELECT robux, asset_id AS assetId FROM advent_day WHERE year = :year AND day = :day", new { year, day });
            if (reward == null) throw new AdventException("Today's gift isn't ready yet. Try again a bit later!");

            var result = new AdventClaimResult { day = day, robux = reward.robux };
            long? userAssetId = null;
            using var economy = ServiceProvider.GetOrCreate<EconomyService>(this);
            using var users = ServiceProvider.GetOrCreate<UsersService>(this);
            if (result.robux > 0)
                await economy.IncrementCurrency(CreatorType.User, userId, CurrencyType.Robux, result.robux);
            if (reward.assetId.HasValue)
            {
                var item = await GetRewardItem(reward.assetId.Value);
                result.item = new AdventItem { id = item.id, name = item.name };
                if ((await users.GetUserAssets(userId, item.id)).Any()) result.alreadyOwned = true;
                else userAssetId = await users.CreateUserAsset(userId, item.id);
            }
            await db.ExecuteAsync(
                "INSERT INTO advent_claim (year, day, user_id, claim_key, robux, asset_id, user_asset_id) VALUES (:year, :day, :userId, :key, :robux, :assetId, :userAssetId)",
                new { year, day, userId, key, robux = result.robux, assetId = reward.assetId, userAssetId });
            return result;
        });
    }

    private class RewardItem
    {
        public long id { get; set; }
        public string name { get; set; } = "";
        public AssetType assetType { get; set; }
        public bool isLimited { get; set; }
        public bool isLimitedUnique { get; set; }
        public ModerationStatus moderationStatus { get; set; }
    }

    /// <summary>Approved, regular (non-limited) wearable items only. Edit this list to allow other item types.</summary>
    private static bool IsRewardable(RewardItem? item) =>
        item != null && !item.isLimited && !item.isLimitedUnique && item.moderationStatus == ModerationStatus.ReviewApproved &&
        item.assetType is AssetType.TeeShirt or AssetType.Hat or AssetType.Shirt or AssetType.Pants or AssetType.Head or AssetType.Face or AssetType.Gear or
            AssetType.Torso or AssetType.RightArm or AssetType.LeftArm or AssetType.LeftLeg or AssetType.RightLeg or
            AssetType.HairAccessory or AssetType.FaceAccessory or AssetType.NeckAccessory or AssetType.ShoulderAccessory or AssetType.FrontAccessory or AssetType.BackAccessory or AssetType.WaistAccessory;

    private async Task<RewardItem> GetRewardItem(long assetId)
    {
        var item = await db.QuerySingleOrDefaultAsync<RewardItem>(
            "SELECT id, name, asset_type AS assetType, is_limited AS isLimited, is_limited_unique AS isLimitedUnique, moderation_status AS moderationStatus FROM asset WHERE id = :assetId FOR SHARE", new { assetId });
        if (!IsRewardable(item))
            throw new AdventException($"Item {assetId} can't be a reward: choose an approved, non-limited wearable item (not a package).");
        return item!;
    }

    // ---------- staff ----------

    public async Task<List<AdventDayConfig>> ListDays(int year)
    {
        var rows = (await db.QueryAsync<AdventDayConfig>(
            "SELECT d.day, d.robux, d.asset_id AS assetId, a.name AS assetName, " +
            "(SELECT count(*) FROM advent_claim c WHERE c.year = d.year AND c.day = d.day)::int AS claims " +
            "FROM advent_day d LEFT JOIN asset a ON a.id = d.asset_id WHERE d.year = :year", new { year })).ToDictionary(r => r.day);
        return Enumerable.Range(1, LastDay).Select(d => rows.TryGetValue(d, out var r) ? r : new AdventDayConfig { day = d }).ToList();
    }

    private async Task EnsureUnclaimed(int year, int day)
    {
        if (await db.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM advent_claim WHERE year = :year AND day = :day)", new { year, day }))
            throw new AdventException($"Players already opened December {day}, so its reward can't be changed any more.");
    }

    public async Task SetDay(int year, int day, long robux, long? assetId, long authorId)
    {
        if (day < 1 || day > LastDay) throw new AdventException("The day must be between 1 and 25.");
        if (robux < 0 || robux > 10000000 || (robux > 0) == assetId.HasValue || assetId <= 0)
            throw new AdventException("Choose either 1–10,000,000 Robux or one item.");
        await InTransaction(async _ =>
        {
            await EnsureUnclaimed(year, day);
            if (assetId.HasValue) await GetRewardItem(assetId.Value);
            await db.ExecuteAsync(
                "INSERT INTO advent_day (year, day, robux, asset_id, updated_by) VALUES (:year, :day, :robux, :assetId, :authorId) " +
                "ON CONFLICT (year, day) DO UPDATE SET robux = excluded.robux, asset_id = excluded.asset_id, updated_by = excluded.updated_by, updated_at = now()",
                new { year, day, robux, assetId, authorId });
            return 0;
        });
    }

    public async Task ClearDay(int year, int day)
    {
        await InTransaction(async _ =>
        {
            await EnsureUnclaimed(year, day);
            await db.ExecuteAsync("DELETE FROM advent_day WHERE year = :year AND day = :day", new { year, day });
            return 0;
        });
    }
}
