using Microsoft.AspNetCore.SignalR;
namespace DieselManagement.Web.Hubs;
[Authorize]
public sealed class UpdatesHub(DieselDbContext db):Hub
{
    public override async Task OnConnectedAsync(){var id=Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!;var role=Context.User!.FindFirstValue(ClaimTypes.Role);var user=await db.Users.AsNoTracking().SingleAsync(u=>u.Id==id);await Groups.AddToGroupAsync(Context.ConnectionId,"user:"+id);await Groups.AddToGroupAsync(Context.ConnectionId,"role:"+role);if(role==Roles.Admin)await Groups.AddToGroupAsync(Context.ConnectionId,"role:"+Roles.Manager);if(role==Roles.Warehouse)await Groups.AddToGroupAsync(Context.ConnectionId,"warehouse:"+user.WarehouseId);var customer=await db.Set<Customer>().AsNoTracking().SingleOrDefaultAsync(c=>c.UserId==id);if(customer is not null)await Groups.AddToGroupAsync(Context.ConnectionId,"customer:"+customer.Id);await base.OnConnectedAsync();}
}
