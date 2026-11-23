using DieselManagement.Application.Abstractions;
namespace DieselManagement.Web.Controllers;
[Authorize(Roles=Roles.Operators+","+Roles.Driver+","+Roles.Warehouse)]
public sealed class DeliveriesController(DieselDbContext db,DeliveryService service):BusinessController(db)
{
    public async Task<IActionResult> Index(string? status, string? q, int page = 1, CancellationToken ct = default,
        int? days = null, string? queue = null)
    {
        var actor = await ActorAsync(ct);
        var query = Deliveries(actor);
        var canPrepare = actor.IsOperator || actor.Role == Roles.Warehouse;
        switch (queue)
        {
            case "active":
                query = query.Where(d => d.Status == "Assigned" || d.Status == "In Transit" || d.Status == "Arrived");
                break;
            case "completed":
                query = query.Where(d => d.Status == "Delivered");
                break;
            case "loading" when canPrepare:
                query = query.Where(d => d.Status == "Assigned" && !d.IsPrepared);
                break;
            case "returns" when canPrepare:
                query = query.Where(d => (d.Status == "Delivered" || d.Status == "Failed") &&
                    d.LoadedLitres > d.DeliveredLitres + d.ReturnedLitres);
                break;
            default:
                queue = null;
                break;
        }
        ViewData["DeliveryQueue"] = queue;
        if (status == "On the road") query = query.Where(d => d.Status == "In Transit" || d.Status == "Arrived");
        else if (!string.IsNullOrWhiteSpace(status)) query = query.Where(d => d.Status == status);
        if (days is 1 or 7 or 30)
        {
            var period = OperationsPeriod.Current(days.Value);
            var start = period.StartUtc;
            var end = period.EndUtc;
            query = status == "Delivered" || queue == "completed"
                ? query.Where(d => d.CompletedAt >= start && d.CompletedAt < end)
                : query.Where(d => d.ScheduledAt >= start && d.ScheduledAt < end);
            ViewData["DeliveryPeriod"] = period;
        }
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(d => d.Id.Contains(q) || Db.Set<DieselOrder>().Any(o => o.Id == d.OrderId &&
                (o.Number.Contains(q) || o.CustomerName.Contains(q))));
        var results = await PageAsync(query.OrderByDescending(d => d.ScheduledAt), page, ct);
        if (actor.Role == Roles.Driver && results.Rows.Count > 0)
        {
            var orderIds = results.Rows.Select(d => d.OrderId).Distinct().ToArray();
            ViewData["DriverStops"] = await Db.Set<DieselOrder>().AsNoTracking().Where(o => orderIds.Contains(o.Id))
                .Select(o => new { o.Id, o.Number, o.CustomerName, o.DeliveryAddress })
                .ToDictionaryAsync(o => o.Id, o => new DeliveryStop(o.Number, o.CustomerName, o.DeliveryAddress), ct);
        }
        return View(results);
    }
    [Authorize(Roles=Roles.Operators+","+Roles.Warehouse)]
    public async Task<IActionResult> Preparation(CancellationToken ct){var a=await ActorAsync(ct);return View(await Db.Set<DieselOrder>().AsNoTracking().Where(o=>(a.IsOperator||o.WarehouseId==a.WarehouseId)&&(o.Status==OrderStates.Approved||o.Status==OrderStates.Scheduled)).OrderBy(o=>o.RequestedDate).ToListAsync(ct));}
    public async Task<IActionResult> Details(string id,CancellationToken ct){var d=await Deliveries(await ActorAsync(ct)).SingleOrDefaultAsync(d=>d.Id==id,ct);if(d is null)return NotFound();return View(new DeliveryDetails(d,await Db.Set<DieselOrder>().AsNoTracking().SingleAsync(o=>o.Id==d.OrderId,ct),await Db.Set<DeliveryTruck>().AsNoTracking().SingleAsync(t=>t.Id==d.TruckId,ct),(await Db.Users.AsNoTracking().SingleAsync(u=>u.Id==d.DriverId,ct)).DisplayName));}
    [HttpGet,Authorize(Roles=Roles.Operators)]public async Task<IActionResult> Schedule(string orderId,CancellationToken ct){var o=await Orders(await ActorAsync(ct)).SingleOrDefaultAsync(o=>o.Id==orderId,ct);if(o is null)return NotFound();await Choices(ct);ViewBag.Order=o;return View(new ScheduleForm{OrderId=o.Id,Quantity=o.RemainingLitres,Version=o.Version});}
    [HttpPost,Authorize(Roles=Roles.Operators)]public async Task<IActionResult> Schedule(ScheduleForm f,CancellationToken ct){if(ModelState.IsValid)try{await service.ScheduleAsync(await ActorAsync(ct),f.OrderId,f.TruckId,f.DriverId,f.Start,f.End,f.Quantity,f.Version,ct);return RedirectToAction("Details","Orders",new{id=f.OrderId});}catch(RuleException e){ModelState.AddModelError("",e.Message);}await Choices(ct);ViewBag.Order=await Orders(await ActorAsync(ct)).SingleOrDefaultAsync(o=>o.Id==f.OrderId,ct);return View(f);}
    private async Task Choices(CancellationToken ct){ViewBag.Trucks=await Db.Set<DeliveryTruck>().AsNoTracking().Where(t=>t.IsActive).ToListAsync(ct);ViewBag.Drivers=await(from u in Db.Users join ur in Db.UserRoles on u.Id equals ur.UserId join role in Db.Roles on ur.RoleId equals role.Id where role.Name==Roles.Driver&&u.IsActive select u).AsNoTracking().ToListAsync(ct);}
    [HttpPost,Authorize(Roles=Roles.Operators+","+Roles.Warehouse)]public async Task<IActionResult> Prepare(string id,long version,CancellationToken ct)=>await ActionAsync(async()=>await service.PrepareAsync(await ActorAsync(ct),id,version,ct),"Deliveries","Details",id);
    [HttpPost,Authorize(Roles=Roles.Driver)]public async Task<IActionResult> Progress(string id,string status,decimal delivered,string? notes,long version,CancellationToken ct)=>await ActionAsync(async()=>await service.ProgressAsync(await ActorAsync(ct),id,status,delivered,notes,version,ct),"Deliveries","Details",id);
    [HttpPost,Authorize(Roles=Roles.Operators+","+Roles.Warehouse)]public async Task<IActionResult> Return(string id,string reason,long version,CancellationToken ct)=>await ActionAsync(async()=>await service.ReturnAsync(await ActorAsync(ct),id,reason,version,ct),"Deliveries","Details",id);
}
