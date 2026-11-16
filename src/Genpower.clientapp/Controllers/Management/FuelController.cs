using Microsoft.AspNetCore.Mvc;
using GenPower.Admin.Fuel;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using GenPower.Documents;
namespace GenPower.Admin.Controllers;

[Area("Management"), Authorize(Roles = "Admin,Manager")]
public sealed class FuelController(FuelDbContext db, FuelService service, ManagerScope scope, UserManager<GenPower.Admin.Models.ApplicationUser> users, BusinessDocumentRenderer pdf) : OperationController
{
    public async Task<IActionResult> Index(string? status, int page = 1, CancellationToken ct = default)
    {
        var q = service.Orders;
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(o => o.Status == status);
        var total = await q.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (total + 14) / 15));
        ViewData["Live"] = true;
        return View(new FuelIndex(await db.Prices.AsNoTracking().SingleOrDefaultAsync(ct), await q.OrderByDescending(o => o.CreatedAt).Skip((page - 1) * 15).Take(15).ToListAsync(ct), page, total));
    }
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await Owners();
        return View(new FuelOrderForm());
    }
    [HttpPost]
    public async Task<IActionResult> Create(FuelOrderForm f, CancellationToken ct)
    {
        string? id = null;
        if (ModelState.IsValid && await ExecuteAsync(async () => id = await service.PlaceAsync(f, ct)))
        {
            TempData["Success"] = "Order saved and queued for DieselFlow. It will be sent when the connection is available.";
            return RedirectToAction(nameof(Details), new
            {
                id
            });
        }
        await Owners();
        return View(f);
    }
    private async Task Owners()
    {
        ViewBag.Owners = scope.IsAdmin ? await users.GetUsersInRoleAsync("Manager") : [];
    }
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        var o = await service.Orders.SingleOrDefaultAsync(o => o.Id == id, ct);
        if (o is null)
            return NotFound();
        ViewData["Live"] = true;
        var invoices = await db.Invoices.AsNoTracking().Where(i => i.OrderId == id).ToListAsync(ct);
        return View(new FuelDetails(o, await db.History.AsNoTracking().Where(h => h.OrderId == id).OrderByDescending(h => h.CreatedAt).ToListAsync(ct), invoices, await db.Payments.AsNoTracking().Where(p => p.OwnerId == o.OwnerId && db.Invoices.Any(i => i.Id == p.InvoiceId && i.OrderId == id)).OrderByDescending(p => p.CreatedAt).ToListAsync(ct)));
    }
    [HttpPost]
    public async Task<IActionResult> Cancel(string id, string reason, long version, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.CancelAsync(id, reason, version, ct)))
            TempData["Success"] = "Cancellation sent for supplier review.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Details), new
        {
            id
        });
    }
    [HttpPost]
    public async Task<IActionResult> Acknowledge(string id, long version, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.AcknowledgeAsync(id, version, ct)))
            TempData["Success"] = "Receipt confirmation queued for the supplier.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Details), new
        {
            id
        });
    }
    [HttpPost]
    public async Task<IActionResult> Pay(string id, string invoiceId, decimal amount, string outcome, string attempt, CancellationToken ct)
    {
        if (!await service.Orders.AnyAsync(o => o.Id == id && db.Invoices.Any(i => i.Id == invoiceId && i.OrderId == id), ct))
            return NotFound();
        if (await ExecuteAsync(() => service.PayAsync(invoiceId, amount, outcome, attempt, ct)))
            TempData["Success"] = "Payment simulation sent. The invoice updates after supplier confirmation.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Details), new
        {
            id
        });
    }
    [HttpPost]
    public async Task<IActionResult> Resolve(string id, string paymentId, string outcome, CancellationToken ct)
    {
        if (!await service.Orders.AnyAsync(o => o.Id == id && db.Invoices.Any(i => i.OrderId == id && db.Payments.Any(p => p.Id == paymentId && p.InvoiceId == i.Id)), ct))
            return NotFound();
        if (await ExecuteAsync(() => service.ResolveAsync(paymentId, outcome, ct)))
            TempData["Success"] = "Payment confirmation queued.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Details), new
        {
            id
        });
    }
    public async Task<IActionResult> InvoicePdf(string id, CancellationToken ct)
    {
        var i = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id && service.Orders.Any(o => o.Id == i.OrderId), ct);
        if (i is null)
            return NotFound();
        var o = await service.Orders.SingleAsync(o => o.Id == i.OrderId, ct);
        return File(pdf.Invoice(new BusinessInvoice("DieselFlow", i.Number, o.Name, o.Address, o.Phone, i.IssuedAt, i.DueAt, i.Status, i.Quantity, i.Price, i.Fee, i.Total, i.Credited, i.Paid, i.UsdToLbp, o.Id[..8])), "application/pdf", i.Number + ".pdf");
    }
}
