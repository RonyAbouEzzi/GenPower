using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
namespace GenPower.Client.Hubs;

[Authorize]
public sealed class UpdatesHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (Context.UserIdentifier is not null)
            await Groups.AddToGroupAsync(Context.ConnectionId, Context.UserIdentifier);
        await base.OnConnectedAsync();
    }
}
