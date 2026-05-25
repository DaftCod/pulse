namespace AnalyticsService.Models;

public class LinkStats
{
    public required string ShortCode { get; set; }
    public required string OriginalUrl { get; set; }
    public long TotalClicks { get; set; }
    public DateTimeOffset LastClickedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
