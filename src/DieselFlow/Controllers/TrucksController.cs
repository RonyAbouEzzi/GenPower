using DieselManagement.Application.Abstractions;
namespace DieselManagement.Web.Controllers;
[Authorize(Roles=Roles.Operators)]
public sealed class TrucksController(DieselDbContext db,InventoryService service,IEmployeeDirectory employees):BusinessController(db)
{
    public async Task<IActionResult> Index(string? q,int page=1,CancellationToken ct=default){var query=Db.Set<DeliveryTruck>().AsNoTracking();if(!string.IsNullOrWhiteSpace(q))query=query.Where(t=>t.PlateNumber.Contains(q));return View(await PageAsync(query.OrderBy(t=>t.PlateNumber),page,ct));}
    [HttpGet]public async Task<IActionResult> Edit(string? id,CancellationToken ct){await Drivers(ct);var t=id is null?null:await Db.Set<DeliveryTruck>().AsNoTracking().SingleOrDefaultAsync(t=>t.Id==id,ct);if(id is not null&&t is null)return NotFound();return View(t is null?new TruckForm():new TruckForm{Id=t.Id,PlateNumber=t.PlateNumber,CapacityLitres=t.CapacityLitres,DriverId=t.DefaultDriverId,IsActive=t.IsActive,Version=t.Version});}
    [HttpPost]public async Task<IActionResult> Edit(TruckForm f,CancellationToken ct)=>await SaveAsync(async()=>await service.SaveTruckAsync(await ActorAsync(ct),f.Id,f.PlateNumber,f.CapacityLitres,f.DriverId,f.IsActive,f.Version,employees,ct),"Edit",f,()=>Drivers(ct));
    private async Task Drivers(CancellationToken ct)=>ViewBag.Drivers=await(from u in Db.Users join ur in Db.UserRoles on u.Id equals ur.UserId join role in Db.Roles on ur.RoleId equals role.Id where role.Name==Roles.Driver&&u.IsActive select u).AsNoTracking().ToListAsync(ct);
}
