using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
namespace GenPower.Admin.Hubs;

[Authorize]
public sealed class UpdatesHub(GenPower.Admin.Security.ManagerScope scope) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (scope.IsAdmin)
            await Groups.AddToGroupAsync(Context.ConnectionId, "admins");
        else if (scope.ManagerId is { } manager)
            await Groups.AddToGroupAsync(Context.ConnectionId, "manager:" + manager);
        await base.OnConnectedAsync();
    }
}
