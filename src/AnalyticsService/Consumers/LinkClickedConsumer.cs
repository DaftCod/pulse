using AnalyticsService.Data;
using AnalyticsService.Hubs;
using AnalyticsService.Models;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Pulse.Contracts.Events;

namespace AnalyticsService.Consumers;

public class LinkClickedConsumer(
    AnalyticsDbContext db,
    IHubContext<AnalyticsHub> hub) : IConsumer<LinkClickedEvent>
{
    public async Task Consume(ConsumeContext<LinkClickedEvent> context)
    {
        var evt = context.Message;

        var clickEvent = new ClickEvent
        {
            Id = evt.Id,
            ShortCode = evt.ShortCode,
            OriginalUrl = evt.OriginalUrl,
            ClickedAt = evt.ClickedAt,
            UserAgent = evt.UserAgent,
            IpAddress = evt.IpAddress,
            Referer = evt.Referer
        };

        db.ClickEvents.Add(clickEvent);

        var stats = await db.LinkStats.FirstOrDefaultAsync(x => x.ShortCode == evt.ShortCode, context.CancellationToken);
        if (stats is null)
        {
            stats = new LinkStats
            {
                ShortCode = evt.ShortCode,
                OriginalUrl = evt.OriginalUrl,
                TotalClicks = 1,
                LastClickedAt = evt.ClickedAt
            };
            db.LinkStats.Add(stats);
        }
        else
        {
            stats.TotalClicks++;
            stats.LastClickedAt = evt.ClickedAt;
            stats.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(context.CancellationToken);

        // Broadcast to SignalR subscribers
        await hub.Clients.Group($"link:{evt.ShortCode}").SendAsync("ClickReceived", new
        {
            shortCode = evt.ShortCode,
            totalClicks = stats.TotalClicks,
            clickedAt = evt.ClickedAt,
            userAgent = evt.UserAgent,
            referer = evt.Referer
        }, context.CancellationToken);

        await hub.Clients.All.SendAsync("StatsUpdated", new
        {
            shortCode = evt.ShortCode,
            originalUrl = evt.OriginalUrl,
            totalClicks = stats.TotalClicks,
            lastClickedAt = stats.LastClickedAt
        }, context.CancellationToken);
    }
}
