namespace DieselManagement.Web.Controllers;
[Authorize(Roles=Roles.Operators)]
public sealed class SystemController(DieselDbContext db):BusinessController(db)
{
    public async Task<IActionResult> Audit(string? q,int page=1,CancellationToken ct=default){var query=Db.Set<AuditLog>().AsNoTracking();if(!string.IsNullOrWhiteSpace(q))query=query.Where(a=>a.Action.Contains(q)||a.ActorId.Contains(q)||a.Detail.Contains(q));return View(await PageAsync(query.OrderByDescending(a=>a.CreatedAt),page,ct));}
    [Authorize(Roles=Roles.Admin)]public async Task<IActionResult> Messages(string? status,int page=1,CancellationToken ct=default){var q=Db.Set<MessageLog>().AsNoTracking();if(!string.IsNullOrWhiteSpace(status))q=q.Where(m=>m.Status==status);ViewBag.Pending=await Db.Set<OutboxMessage>().CountAsync(o=>o.PublishedAt==null,ct);return View(await PageAsync(q.OrderByDescending(m=>m.CreatedAt),page,ct));}
}
