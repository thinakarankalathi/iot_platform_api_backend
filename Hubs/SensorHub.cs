using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace IotPlatform.Api.Hubs;

[Authorize]
public class SensorHub : Hub
{
    public async Task SubscribeToParameter(string parameterId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"param_{parameterId}");
    }

    public async Task UnsubscribeFromParameter(string parameterId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"param_{parameterId}");
    }

    public async Task SubscribeToStation(string stationId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"station_{stationId}");
    }

    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await base.OnDisconnectedAsync(exception);
    }
}
