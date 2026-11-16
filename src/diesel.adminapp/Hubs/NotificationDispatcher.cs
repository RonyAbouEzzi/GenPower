using Microsoft.AspNetCore.SignalR;
namespace DieselManagement.Web.Hubs;
// Database-backed dispatch means a slow transaction or worker restart cannot skip a committed notification.
public sealed class NotificationDispatcher(IServiceScopeFactory scopes,IHubContext<UpdatesHub> hub,ILogger<NotificationDispatcher> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested){try{await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<DieselDbContext>();
            var notes=await db.Set<Notification>().Where(n=>n.RealtimeSentAt==null).OrderBy(n=>n.CreatedAt).Take(100).ToListAsync(ct);
            foreach(var n in notes){var group=n.UserId is not null?"user:"+n.UserId:n.CustomerId is not null?"customer:"+n.CustomerId:n.WarehouseId is not null?"warehouse:"+n.WarehouseId:"role:"+n.Role;
                await hub.Clients.Group(group).SendAsync("notification",new{n.Id,n.Title,n.Body,n.OrderId},ct);n.RealtimeSentAt=DateTime.UtcNow;}
            if(notes.Count>0)await db.SaveChangesAsync(ct);
        }catch(Exception ex)when(!ct.IsCancellationRequested){log.LogWarning(ex,"Supplier notifications will retry");}await Task.Delay(1500,ct);}
    }
}
