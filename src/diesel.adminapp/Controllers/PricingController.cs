namespace DieselManagement.Web.Controllers;
[Authorize(Roles=Roles.Operators)]
public sealed class PricingController(DieselDbContext db,InventoryService service):BusinessController(db)
{
    [HttpGet]public async Task<IActionResult> Index(CancellationToken ct){var p=await Db.Set<DieselPrice>().AsNoTracking().Where(p=>p.IsCurrent).SingleOrDefaultAsync(ct);ViewBag.History=await Db.Set<DieselPrice>().AsNoTracking().OrderByDescending(p=>p.CreatedAt).Take(100).ToListAsync(ct);return View(p is null?new PriceForm():new PriceForm{Price=p.PricePerLitre,Fee=p.DeliveryFee,UsdToLbp=p.UsdToLbp});}
    [HttpPost]public async Task<IActionResult> Index(PriceForm f,CancellationToken ct)=>await SaveAsync(async()=>await service.SetPriceAsync(await ActorAsync(ct),f.Price,f.Fee,f.UsdToLbp,ct),"Index",f,async()=>ViewBag.History=await Db.Set<DieselPrice>().AsNoTracking().OrderByDescending(p=>p.CreatedAt).Take(100).ToListAsync(ct));
}
