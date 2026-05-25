namespace ShortenerApi.Features.Links;

public record CreateLinkRequest(string OriginalUrl, string? CustomCode = null, DateTimeOffset? ExpiresAt = null);

public record CreateLinkResponse(string ShortCode, string ShortUrl, string OriginalUrl, DateTimeOffset CreatedAt);
