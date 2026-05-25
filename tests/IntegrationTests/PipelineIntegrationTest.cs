using System.Net.Http.Json;
using System.Text.Json;
using AnalyticsService.Data;
using MassTransit;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShortenerApi.Data;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace IntegrationTests;

public class PipelineIntegrationTest : IAsyncLifetime
{
    private readonly PostgreSqlContainer _shortenerDb = new PostgreSqlBuilder()
        .WithDatabase("pulse_shortener")
        .WithUsername("pulse")
        .WithPassword("pulse")
        .Build();

    private readonly PostgreSqlContainer _analyticsDb = new PostgreSqlBuilder()
        .WithDatabase("pulse_analytics")
        .WithUsername("pulse")
        .WithPassword("pulse")
        .Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:3.13-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    private WebApplicationFactory<ShortenerApi.ShortenerApiMarker> _shortenerFactory = null!;
    private WebApplicationFactory<AnalyticsService.AnalyticsServiceMarker> _analyticsFactory = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            _shortenerDb.StartAsync(),
            _analyticsDb.StartAsync(),
            _rabbitMq.StartAsync());

        _shortenerFactory = new WebApplicationFactory<ShortenerApi.ShortenerApiMarker>()
            .WithWebHostBuilder(host =>
            {
                host.ConfigureServices(services =>
                {
                    var descriptor = services.SingleOrDefault(d =>
                        d.ServiceType == typeof(DbContextOptions<ShortenerDbContext>));
                    if (descriptor is not null) services.Remove(descriptor);

                    services.AddDbContext<ShortenerDbContext>(opts =>
                        opts.UseNpgsql(_shortenerDb.GetConnectionString()));

                    ReplaceMassTransit(services, _rabbitMq.GetConnectionString());
                });
            });

        _analyticsFactory = new WebApplicationFactory<AnalyticsService.AnalyticsServiceMarker>()
            .WithWebHostBuilder(host =>
            {
                host.ConfigureServices(services =>
                {
                    var descriptor = services.SingleOrDefault(d =>
                        d.ServiceType == typeof(DbContextOptions<AnalyticsDbContext>));
                    if (descriptor is not null) services.Remove(descriptor);

                    services.AddDbContext<AnalyticsDbContext>(opts =>
                        opts.UseNpgsql(_analyticsDb.GetConnectionString()));

                    ReplaceMassTransit(services, _rabbitMq.GetConnectionString());
                });
            });

        // Warm up both apps (triggers DB migrations)
        using var _ = _shortenerFactory.CreateClient();
        using var __ = _analyticsFactory.CreateClient();
    }

    [Fact]
    public async Task FullPipeline_CreateLink_Click_ReceiveAnalytics()
    {
        // Arrange
        var shortenerClient = _shortenerFactory.CreateClient();
        var analyticsClient = _analyticsFactory.CreateClient();

        var hubUrl = _analyticsFactory.Server.BaseAddress + "hubs/analytics";
        var hubConnection = new HubConnectionBuilder()
            .WithUrl(hubUrl, opts => opts.HttpMessageHandlerFactory = _ => _analyticsFactory.Server.CreateHandler())
            .Build();

        var statsUpdates = new List<JsonElement>();
        hubConnection.On<JsonElement>("StatsUpdated", update => statsUpdates.Add(update));

        await hubConnection.StartAsync();

        // Act: create short link
        var createResp = await shortenerClient.PostAsJsonAsync("/api/links", new
        {
            originalUrl = "https://example.com/very-long-url"
        });
        createResp.EnsureSuccessStatusCode();

        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var shortCode = created.GetProperty("shortCode").GetString()!;

        Assert.NotEmpty(shortCode);

        // Act: follow the short link (triggers LinkClicked event)
        var redirectClient = _shortenerFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        var redirectResp = await redirectClient.GetAsync($"/{shortCode}");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, redirectResp.StatusCode);

        // Wait for async event processing
        await Task.Delay(TimeSpan.FromSeconds(3));

        // Assert: analytics DB has the click
        using var scope = _analyticsFactory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        var clickCount = await db.ClickEvents.CountAsync(x => x.ShortCode == shortCode);
        Assert.Equal(1, clickCount);

        var stats = await db.LinkStats.FirstOrDefaultAsync(x => x.ShortCode == shortCode);
        Assert.NotNull(stats);
        Assert.Equal(1, stats.TotalClicks);

        // Assert: SignalR received StatsUpdated broadcast
        Assert.Contains(statsUpdates, u =>
            u.GetProperty("shortCode").GetString() == shortCode &&
            u.GetProperty("totalClicks").GetInt64() == 1);

        await hubConnection.StopAsync();
    }

    public async Task DisposeAsync()
    {
        await _shortenerFactory.DisposeAsync();
        await _analyticsFactory.DisposeAsync();
        await Task.WhenAll(
            _shortenerDb.DisposeAsync().AsTask(),
            _analyticsDb.DisposeAsync().AsTask(),
            _rabbitMq.DisposeAsync().AsTask());
    }

    private static void ReplaceMassTransit(IServiceCollection services, string rabbitMqConnectionString)
    {
        var massTransitDescriptors = services
            .Where(d => d.ServiceType.Namespace?.StartsWith("MassTransit") == true)
            .ToList();
        foreach (var d in massTransitDescriptors) services.Remove(d);

        services.AddMassTransit(x =>
        {
            x.AddConsumer<AnalyticsService.Consumers.LinkClickedConsumer>();
            x.UsingRabbitMq((ctx, cfg) =>
            {
                cfg.Host(new Uri(rabbitMqConnectionString));
                cfg.ConfigureEndpoints(ctx);
            });
        });
    }
}
