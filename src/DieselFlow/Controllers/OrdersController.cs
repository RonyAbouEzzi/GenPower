using DieselManagement.Application.Abstractions;
namespace DieselManagement.Web.Controllers;
[Authorize(Roles=Roles.Operators+","+Roles.Customer)]
public sealed class OrdersController(DieselDbContext db,OrderService service):BusinessController(db)
{
    public async Task<IActionResult> Index(string? q,string? status,string sort="newest",int page=1,CancellationToken ct=default){var query=Orders(await ActorAsync(ct));if(!string.IsNullOrWhiteSpace(q))query=query.Where(o=>o.Number.Contains(q)||o.CustomerName.Contains(q));if(!string.IsNullOrWhiteSpace(status))query=query.Where(o=>o.Status==status);query=sort=="date"?query.OrderBy(o=>o.RequestedDate):sort=="quantity"?query.OrderByDescending(o=>o.RequestedLitres):query.OrderByDescending(o=>o.CreatedAt);return View(await PageAsync(query,page,ct));}
    public async Task<IActionResult> Details(string id,CancellationToken ct){var a=await ActorAsync(ct);var o=await Orders(a).SingleOrDefaultAsync(o=>o.Id==id,ct);if(o is null)return NotFound();return View(new OrderDetails(o,await Db.Set<OrderStatusHistory>().AsNoTracking().Where(h=>h.OrderId==id).OrderBy(h=>h.CreatedAt).ToListAsync(ct),await Db.Set<Delivery>().AsNoTracking().Where(d=>d.OrderId==id).OrderByDescending(d=>d.CreatedAt).ToListAsync(ct),await Db.Set<Invoice>().AsNoTracking().Where(i=>i.OrderId==id).ToListAsync(ct),a.IsOperator?await Db.Set<DieselTank>().AsNoTracking().Where(t=>t.IsActive).ToListAsync(ct):[]));}
    [HttpGet]
    public async Task<IActionResult> Create(string? customerId, decimal? litres, CancellationToken ct)
    {
        var actor = await ActorAsync(ct);
        var form = new OrderForm { CustomerId = actor.Role == Roles.Customer ? actor.CustomerId! : customerId ?? "" };
        if (litres is decimal quantity && Quantities.IsValid(quantity))
            form.Quantity = quantity;
        await Choices(actor, form.CustomerId, ct);
        return View(form);
    }
    [HttpPost]public async Task<IActionResult> Create(OrderForm f,CancellationToken ct){var a=await ActorAsync(ct);if(a.Role==Roles.Customer&&f.CustomerId!=a.CustomerId)return Forbid();if(ModelState.IsValid)try{var id=await service.PlaceAsync(a,f.CustomerId,f.AddressId,f.Quantity,f.RequestedDate,ct);TempData["Success"]="Order sent to the supplier for approval.";return RedirectToAction(nameof(Details),new{id});}catch(RuleException e){ModelState.AddModelError("",e.Message);}await Choices(a,f.CustomerId,ct);return View(f);}
    private async Task Choices(Actor a,string customer,CancellationToken ct){if(!a.IsOperator&&customer!=a.CustomerId)throw new RuleException("Customer not available.");ViewBag.Customers=await Db.Set<Customer>().AsNoTracking().Where(c=>c.IsActive&&(a.IsOperator||c.Id==a.CustomerId)&&c.Source=="Direct").OrderBy(c=>c.Name).ToListAsync(ct);ViewBag.Addresses=await Db.Set<CustomerAddress>().AsNoTracking().Where(d=>d.CustomerId==customer&&d.IsActive).ToListAsync(ct);ViewBag.Price=await Db.Set<DieselPrice>().AsNoTracking().SingleOrDefaultAsync(p=>p.IsCurrent,ct);}
    [HttpPost,Authorize(Roles=Roles.Operators)]public async Task<IActionResult> Approve(string id,string tankId,decimal quantity,long version,CancellationToken ct)=>await ActionAsync(async()=>await service.ApproveAsync(await ActorAsync(ct),id,tankId,quantity,version,ct),"Orders","Details",id);
    [HttpPost,Authorize(Roles=Roles.Operators)]public async Task<IActionResult> Reject(string id,string reason,long version,CancellationToken ct)=>await ActionAsync(async()=>await service.RejectAsync(await ActorAsync(ct),id,reason,version,ct),"Orders","Details",id);
    [HttpPost]public async Task<IActionResult> Cancel(string id,string reason,long version,CancellationToken ct)=>await ActionAsync(async()=>await service.CancelAsync(await ActorAsync(ct),id,reason,version,ct),"Orders","Details",id);
    [HttpPost]public async Task<IActionResult> Acknowledge(string id,decimal received,long version,CancellationToken ct)=>await ActionAsync(async()=>await service.AcknowledgeAsync(await ActorAsync(ct),id,received,version,ct),"Orders","Details",id);
}
