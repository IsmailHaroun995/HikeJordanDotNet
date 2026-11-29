using HikeJordanDotNet.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace HikeJordanDotNet.Pages;

public class LeaderboardModel(HikeJordanDbContext db) : PageModel
{
    /// <summary>The "This month" chip: a rolling 30-day window, not a calendar month.</summary>
    public const string PeriodMonth = "month";

    /// <summary>The "All time" chip: every logged hike, with no date cut-off.</summary>
    public const string PeriodAll = "all";

    /// <summary>
    /// The period used when ?period is missing or unrecognised. Defaults to the month
    /// window so the page opens on a ranking that still moves, rather than an all-time
    /// list that barely changes once the top spots are taken.
    /// </summary>
    public const string DefaultPeriod = PeriodMonth;

    /// <summary>
    /// One ranked hiker. <c>Elevation</c> sums an optional per-post field, so 0 means
    /// nobody entered elevation on those hikes — the view hides it rather than showing "0 m".
    /// </summary>
    public record Row(AppUser User, decimal Distance, int Hikes, int Elevation);

    public IReadOnlyList<Row> Rows { get; private set; } = [];
    public string Period { get; private set; } = DefaultPeriod;

    public async Task OnGetAsync(string? period)
    {
        Period = period == PeriodAll ? PeriodAll : DefaultPeriod;
        var since = Period == PeriodMonth ? DateTime.UtcNow.AddDays(-30) : DateTime.MinValue;

        var agg = await db.Posts
            .Where(p => !p.IsHidden && p.DistanceKm != null && p.CreatedAtUtc >= since)
            .GroupBy(p => p.AuthorId)
            .Select(g => new
            {
                AuthorId = g.Key,
                Distance = g.Sum(p => p.DistanceKm ?? 0),
                Hikes = g.Count(),
                Elevation = g.Sum(p => p.ElevationGainM ?? 0)
            })
            .OrderByDescending(x => x.Distance)
            .Take(50)
            .ToListAsync();

        var ids = agg.Select(a => a.AuthorId).ToList();
        var users = await db.Users
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id);

        Rows = agg
            .Where(a => users.ContainsKey(a.AuthorId))
            .Select(a => new Row(users[a.AuthorId], a.Distance, a.Hikes, a.Elevation))
            .ToList();
    }
}
