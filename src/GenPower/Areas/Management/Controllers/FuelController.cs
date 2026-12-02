using Microsoft.AspNetCore.Mvc;
using GenPower.Admin.Fuel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using GenPower.Documents;
using GenPower.Client.Infrastructure;
namespace GenPower.Admin.Controllers;

[Area("Management"), Authorize(Roles = "Admin,Manager")]
public sealed class FuelController(FuelDbContext db, FuelService service, FuelStorageService storage,
    FuelCheckoutService checkout, BusinessDocumentRenderer pdf) : OperationController
{
    public async Task<IActionResult> Index(string? status, string? q, int page = 1, CancellationToken ct = default)
    {
        var term = ListSearch.Normalize(q);
        var orders = service.Orders;
        if (!string.IsNullOrWhiteSpace(status))
            orders = orders.Where(o => o.Status == status);
        if (term.Length != 0)
            orders = orders.Where(o => o.Name.Contains(term) || o.Address.Contains(term) || o.Status.Contains(term) || o.Id.Contains(term) ||
                o.WarehouseName != null && o.WarehouseName.Contains(term) || o.GeneratorName != null && o.GeneratorName.Contains(term));
        var listing = await PageResult<FuelOrder>.ReadAsync(orders.OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id), page, ct, pageSize: 15);
        ViewData["Live"] = true;
        ViewData["ListSearch"] = term;
        return View(new FuelIndex(await db.Prices.AsNoTracking().SingleOrDefaultAsync(ct), listing));
    }
    [HttpGet]
    public async Task<IActionResult> Create(string? warehouseId, CancellationToken ct)
    {
        var warehouses = await Populate(ct);
        var selected = warehouseId is null
            ? (warehouses.Count == 1 ? warehouses[0] : null)
            : warehouses.FirstOrDefault(w => w.Warehouse.Id == warehouseId);
        if (warehouseId is not null && selected is null)
            return NotFound();

        return View(new FuelOrderForm
        {
            WarehouseId = selected?.Warehouse.Id ?? "", WarehouseVersion = selected?.Warehouse.Version ?? 0,
            Quantity = Math.Min(2_000_000, selected?.AvailableLitres ?? 0),
            QuotedPriceId = (ViewBag.Price as FuelPrice)?.PriceId
        });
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
        var warehouses = await Populate(ct);
        f.QuotedPriceId = (ViewBag.Price as FuelPrice)?.PriceId;
        f.WarehouseVersion = warehouses.FirstOrDefault(w => w.Warehouse.Id == f.WarehouseId)?.Warehouse.Version ?? 0;
        ModelState.Remove(nameof(f.QuotedPriceId));
        ModelState.Remove(nameof(f.WarehouseVersion));
        return View(f);
    }
    private async Task<IReadOnlyList<FuelWarehouseQuote>> Populate(CancellationToken ct)
    {
        var warehouses = await storage.QuotesAsync(ct);
        ViewBag.Warehouses = warehouses;
        ViewBag.Price = await db.Prices.AsNoTracking().SingleOrDefaultAsync(ct);
        return warehouses;
    }
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        var o = await service.Orders.SingleOrDefaultAsync(o => o.Id == id, ct);
        if (o is null)
            return NotFound();
        ViewData["Live"] = true;
        ViewData["FuelStripeConfigured"] = checkout.Configured;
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
    public async Task<IActionResult> Checkout(string id, string invoiceId, CancellationToken ct)
    {
        string? url = null;
        if (!await CheckoutActionAsync(async () => url = await checkout.StartAsync(id, invoiceId, ct)))
            FlashErrors();
        return url is null ? RedirectToAction(nameof(Details), new { id }) : Redirect(url);
    }

    [HttpGet]
    public async Task<IActionResult> Complete(string id, string sessionId, CancellationToken ct)
    {
        var orderId = await checkout.OwnedOrderAsync(id, ct);
        if (orderId is null)
            return NotFound();
        if (!await CheckoutActionAsync(() => checkout.RefreshAsync(id, sessionId, ct)))
            FlashErrors();
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    [HttpGet]
    public async Task<IActionResult> CancelCheckout(string id, CancellationToken ct)
    {
        var orderId = await checkout.OwnedOrderAsync(id, ct);
        return orderId is null ? NotFound() : RedirectToAction(nameof(Details), new { id = orderId });
    }

    private async Task<bool> CheckoutActionAsync(Func<Task> action)
    {
        try { return await ExecuteAsync(action); }
        catch (GenPower.Client.Services.BusinessRuleException ex) { ModelState.AddModelError("", ex.Message); }
        catch (Stripe.StripeException) { ModelState.AddModelError("", "Stripe Checkout is temporarily unavailable. Try again from this invoice."); }
        return false;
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
