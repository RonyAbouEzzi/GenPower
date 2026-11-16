using DieselManagement.Application.Abstractions;
namespace DieselManagement.Web.Controllers;
[Authorize]
public abstract class BusinessController(DieselDbContext db):Controller
{
    protected DieselDbContext Db=>db;
    protected async Task<Actor> ActorAsync(CancellationToken ct=default){var id=User.FindFirstValue(ClaimTypes.NameIdentifier)!;var user=await db.Users.AsNoTracking().SingleAsync(u=>u.Id==id,ct);var role=User.FindFirstValue(ClaimTypes.Role)??"";var customer=role==Roles.Customer?await db.Set<Customer>().AsNoTracking().Where(c=>c.UserId==id).Select(c=>c.Id).SingleOrDefaultAsync(ct):null;return new(id,role,user.WarehouseId,customer);}
    protected IQueryable<DieselOrder> Orders(Actor a)=>a.IsOperator?db.Set<DieselOrder>().AsNoTracking():a.Role==Roles.Customer?db.Set<DieselOrder>().AsNoTracking().Where(o=>o.CustomerId==a.CustomerId):db.Set<DieselOrder>().AsNoTracking().Where(o=>false);
    protected IQueryable<Delivery> Deliveries(Actor a){var q=db.Set<Delivery>().AsNoTracking();return a.IsOperator?q:a.Role==Roles.Driver?q.Where(d=>d.DriverId==a.Id):a.Role==Roles.Warehouse?q.Where(d=>d.WarehouseId==a.WarehouseId):q.Where(d=>db.Set<DieselOrder>().Any(o=>o.Id==d.OrderId&&o.CustomerId==a.CustomerId));}
    protected IQueryable<Invoice> Invoices(Actor a)=>a.IsOperator?db.Set<Invoice>().AsNoTracking():db.Set<Invoice>().AsNoTracking().Where(i=>a.Role==Roles.Customer&&i.CustomerId==a.CustomerId);
    protected IQueryable<Notification> Notifications(Actor a)=>db.Set<Notification>().AsNoTracking().Where(n=>n.UserId==a.Id||(n.CustomerId!=null&&n.CustomerId==a.CustomerId)||(n.Role==a.Role&&(n.WarehouseId==null||n.WarehouseId==a.WarehouseId))||(a.Role==Roles.Admin&&n.Role==Roles.Manager));
    protected async Task<Paged<T>> PageAsync<T>(IQueryable<T> q,int page,CancellationToken ct){var count=await q.CountAsync(ct);page=Math.Clamp(page,1,Math.Max(1,(count+14)/15));return new(await q.Skip((page-1)*15).Take(15).ToListAsync(ct),count,page);}
    protected async Task<IActionResult> SaveAsync(Func<Task> action,string view,object model,Func<Task>? populate=null){if(ModelState.IsValid)try{await action();TempData["Success"]="Changes saved.";return RedirectToAction("Index");}catch(RuleException e){ModelState.AddModelError("",e.Message);}if(populate is not null)await populate();return View(view,model);}
    protected async Task<IActionResult> ActionAsync(Func<Task> action,string controller,string actionName="Index",string? id=null){try{await action();TempData["Success"]="Changes saved.";}catch(RuleException e){TempData["Error"]=e.Message;}return RedirectToAction(actionName,controller,new{id});}
}
