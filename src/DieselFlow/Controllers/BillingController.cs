using GenPower.Documents;
namespace DieselManagement.Web.Controllers;
[Authorize(Roles=Roles.Operators+","+Roles.Customer)]
public sealed class BillingController(DieselDbContext db,BillingService service,BusinessDocumentRenderer pdf):BusinessController(db)
{
    public async Task<IActionResult> Index(string? status,string? q,int page=1,CancellationToken ct=default){var query=Invoices(await ActorAsync(ct));if(!string.IsNullOrWhiteSpace(status))query=query.Where(i=>i.Status==status);if(!string.IsNullOrWhiteSpace(q))query=query.Where(i=>i.Number.Contains(q)||i.CustomerName.Contains(q));return View(await PageAsync(query.OrderByDescending(i=>i.CreatedAt),page,ct));}
    private async Task<InvoiceDetails?> Read(string id, CancellationToken ct, bool includeOrderLedger = false)
    {
        var invoices = Invoices(await ActorAsync(ct));
        var invoice = await invoices.SingleOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null) return null;

        var order = await Db.Set<DieselOrder>().AsNoTracking().SingleAsync(o => o.Id == invoice.OrderId, ct);
        if (!includeOrderLedger) return new(invoice, order, [], []);

        var payments = await Db.Set<Payment>().AsNoTracking().Where(p => p.InvoiceId == id)
            .OrderByDescending(p => p.CreatedAt).ToListAsync(ct);
        var orderInvoices = await invoices.Where(i => i.OrderId == order.Id).OrderBy(i => i.CreatedAt).ToListAsync(ct);
        return new(invoice, order, payments, orderInvoices);
    }
    public async Task<IActionResult> Details(string id,CancellationToken ct){var m=await Read(id,ct,includeOrderLedger:true);return m is null?NotFound():View(m);}
    public async Task<IActionResult> Pdf(string id,CancellationToken ct){var m=await Read(id,ct);if(m is null)return NotFound();var i=m.Invoice;return File(pdf.Invoice(new BusinessInvoice("DieselFlow",i.Number,i.CustomerName,i.DeliveryAddress,m.Order.ContactNumber,i.CreatedAt,i.DueAt,i.Status,i.QuantityLitres,i.PricePerLitre,i.DeliveryFee,i.Total,i.CreditedAmount,i.PaidAmount,i.UsdToLbp,m.Order.Number)),"application/pdf",i.Number+".pdf");}
    [HttpPost]public async Task<IActionResult> Pay(string id,decimal amount,string method,string outcome,string attempt,string? note,CancellationToken ct)=>await ActionAsync(async()=>{await service.PayAsync(await ActorAsync(ct),id,amount,method,outcome,attempt,note??"",ct);},"Billing","Details",id);
    [HttpPost]public async Task<IActionResult> Confirm(string id,string paymentId,string outcome,CancellationToken ct)=>await ActionAsync(async()=>{var a=await ActorAsync(ct);if(!await Db.Set<Payment>().AnyAsync(p=>p.Id==paymentId&&p.InvoiceId==id&&(a.IsOperator||p.CustomerId==a.CustomerId),ct))throw new RuleException("Payment not found.");await service.ConfirmAsync(a,paymentId,outcome,ct);},"Billing","Details",id);
    [HttpPost,Authorize(Roles=Roles.Operators)]public async Task<IActionResult> Refund(string id,decimal amount,string reason,string attempt,CancellationToken ct)=>await ActionAsync(async()=>await service.RefundAsync(await ActorAsync(ct),id,amount,reason,attempt,ct),"Billing","Details",id);
    public async Task<IActionResult> Payments(string? outcome,int page=1,CancellationToken ct=default){var a=await ActorAsync(ct);var query=Db.Set<Payment>().AsNoTracking().Where(p=>a.IsOperator||p.CustomerId==a.CustomerId);if(!string.IsNullOrWhiteSpace(outcome))query=query.Where(p=>p.Outcome==outcome);return View(await PageAsync(query.OrderByDescending(p=>p.CreatedAt),page,ct));}
}
