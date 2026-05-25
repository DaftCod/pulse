using Microsoft.AspNetCore.SignalR;

namespace AnalyticsService.Hubs;

public class AnalyticsHub : Hub
{
    public async Task SubscribeToLink(string shortCode)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"link:{shortCode}");
    }

    public async Task UnsubscribeFromLink(string shortCode)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"link:{shortCode}");
    }
}
