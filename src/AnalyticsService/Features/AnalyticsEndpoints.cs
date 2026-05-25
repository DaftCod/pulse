using AnalyticsService.Data;
using Microsoft.EntityFrameworkCore;

namespace AnalyticsService.Features;

public static class AnalyticsEndpoints
{
    public static IEndpointRouteBuilder MapAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/analytics");

        group.MapGet("/stats", GetAllStats);
        group.MapGet("/stats/{shortCode}", GetStatsByCode);
        group.MapGet("/clicks/{shortCode}", GetClicksByCode);

        return app;
    }

    private static async Task<IResult> GetAllStats(AnalyticsDbContext db, CancellationToken ct)
    {
        var stats = await db.LinkStats.OrderByDescending(x => x.TotalClicks).Take(100).ToListAsync(ct);
        return Results.Ok(stats);
    }

    private static async Task<IResult> GetStatsByCode(string shortCode, AnalyticsDbContext db, CancellationToken ct)
    {
        var stats = await db.LinkStats.FirstOrDefaultAsync(x => x.ShortCode == shortCode, ct);
        return stats is null ? Results.NotFound() : Results.Ok(stats);
    }

    private static async Task<IResult> GetClicksByCode(
        string shortCode,
        AnalyticsDbContext db,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var clicks = await db.ClickEvents
            .Where(x => x.ShortCode == shortCode)
            .OrderByDescending(x => x.ClickedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Results.Ok(clicks);
    }
}
