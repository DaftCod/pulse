namespace Pulse.Contracts.Events;

public record LinkClickedEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string ShortCode { get; init; }
    public required string OriginalUrl { get; init; }
    public required DateTimeOffset ClickedAt { get; init; }
    public string? UserAgent { get; init; }
    public string? IpAddress { get; init; }
    public string? Referer { get; init; }
}
