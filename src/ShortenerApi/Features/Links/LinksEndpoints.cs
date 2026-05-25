using MassTransit;
using Microsoft.EntityFrameworkCore;
using Pulse.Contracts.Events;
using ShortenerApi.Data;
using ShortenerApi.Models;

namespace ShortenerApi.Features.Links;

public static class LinksEndpoints
{
    public static IEndpointRouteBuilder MapLinksEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/links");

        group.MapPost("/", CreateLink);
        group.MapGet("/{code}", GetLink);
        group.MapGet("/", ListLinks);

        app.MapGet("/{code}", RedirectToOriginal);

        return app;
    }

    private static async Task<IResult> CreateLink(
        CreateLinkRequest request,
        ShortenerDbContext db,
        IHttpContextAccessor httpContextAccessor,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.OriginalUrl) || !Uri.TryCreate(request.OriginalUrl, UriKind.Absolute, out _))
            return Results.BadRequest("Invalid URL.");

        var code = request.CustomCode?.Trim() ?? GenerateCode();

        if (await db.ShortLinks.AnyAsync(x => x.Code == code, ct))
            return Results.Conflict("Code already in use.");

        var link = new ShortLink
        {
            Code = code,
            OriginalUrl = request.OriginalUrl,
            ExpiresAt = request.ExpiresAt
        };

        db.ShortLinks.Add(link);
        await db.SaveChangesAsync(ct);

        var req = httpContextAccessor.HttpContext!.Request;
        var shortUrl = $"{req.Scheme}://{req.Host}/{code}";

        return Results.Created($"/api/links/{code}", new CreateLinkResponse(code, shortUrl, link.OriginalUrl, link.CreatedAt));
    }

    private static async Task<IResult> GetLink(string code, ShortenerDbContext db, CancellationToken ct)
    {
        var link = await db.ShortLinks.FirstOrDefaultAsync(x => x.Code == code, ct);
        return link is null ? Results.NotFound() : Results.Ok(link);
    }

    private static async Task<IResult> ListLinks(
        ShortenerDbContext db,
        IHttpContextAccessor httpContextAccessor,
        CancellationToken ct)
    {
        var links = await db.ShortLinks.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(ct);
        var req = httpContextAccessor.HttpContext!.Request;
        var baseUrl = $"{req.Scheme}://{req.Host}";
        var response = links.Select(l => new CreateLinkResponse(l.Code, $"{baseUrl}/{l.Code}", l.OriginalUrl, l.CreatedAt));
        return Results.Ok(response);
    }

    private static async Task<IResult> RedirectToOriginal(
        string code,
        ShortenerDbContext db,
        IPublishEndpoint publishEndpoint,
        IHttpContextAccessor httpContextAccessor,
        CancellationToken ct)
    {
        var link = await db.ShortLinks.FirstOrDefaultAsync(x => x.Code == code && x.IsActive, ct);

        if (link is null)
            return Results.NotFound();

        if (link.ExpiresAt.HasValue && link.ExpiresAt < DateTimeOffset.UtcNow)
            return Results.StatusCode(410);

        var ctx = httpContextAccessor.HttpContext!;

        await publishEndpoint.Publish(new LinkClickedEvent
        {
            ShortCode = code,
            OriginalUrl = link.OriginalUrl,
            ClickedAt = DateTimeOffset.UtcNow,
            UserAgent = ctx.Request.Headers.UserAgent.ToString(),
            IpAddress = ctx.Connection.RemoteIpAddress?.ToString(),
            Referer = ctx.Request.Headers.Referer.ToString()
        }, ct);

        return Results.Redirect(link.OriginalUrl, permanent: false);
    }

    private static string GenerateCode()
    {
        var chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        return new string(Enumerable.Range(0, 8).Select(_ => chars[Random.Shared.Next(chars.Length)]).ToArray());
    }
}
