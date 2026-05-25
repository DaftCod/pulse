namespace AnalyticsService.Models;

public class ClickEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ShortCode { get; set; }
    public required string OriginalUrl { get; set; }
    public DateTimeOffset ClickedAt { get; set; }
    public string? UserAgent { get; set; }
    public string? IpAddress { get; set; }
    public string? Referer { get; set; }
}
