using GenPower.Admin.Data;
using GenPower.Admin.Hubs;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using GenPower.Client.Data;
using GenPower.Contracts;
using GenPower.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Admin.Controllers;

[Area("Management"), Authorize(Roles = "Admin,Manager,Collector")]
public sealed class CollectionsController(AdminDbContext db, ClientDbContext residentDb, ManagerScope scope,
    CollectorService service, GenPower.Admin.Services.InvoiceDocumentService documents, InvoicePdfRenderer pdf,
    IHubContext<UpdatesHub> hub, ILogger<CollectionsController> logger) : OperationController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? period, CancellationToken ct)
    {
        period ??= BillingRules.CurrentPeriod;
        if (!await ExecuteAsync(() => { BillingRules.ValidatePeriod(period); return Task.CompletedTask; }))
            return View(new CollectionsViewModel(period, [], []));
        var areaNames = scope.IsCollector
            ? await (from assignment in db.CollectorAreas
                     join area in db.Areas on assignment.AreaId equals area.Id
                     where assignment.CollectorId == scope.CollectorId && area.IsActive
                     orderby area.Name select area.Name).ToListAsync(ct)
            : [];
        var subscriptions = db.Subscriptions.AsNoTracking().Where(s => s.Status == "Active");
        var active = await subscriptions.Include(s => s.Customer).Include(s => s.Meter).OrderBy(s => s.Customer.FullName).ToListAsync(ct);
        var visits = await db.CollectorMeterVisits.AsNoTracking()
            .Where(v => v.Period == period && subscriptions.Any(s => s.Id == v.SubscriptionId && s.ManagerId == v.ManagerId))
            .ToDictionaryAsync(v => v.SubscriptionId, ct);
        var readings = await db.MeterReadings.AsNoTracking().Where(r => r.Period == period && subscriptions.Any(s => s.Id == r.SubscriptionId))
            .ToDictionaryAsync(r => r.MeterId, ct);
        var invoices = await db.Invoices.AsNoTracking().Where(i => i.Period == period && subscriptions.Any(s => s.Id == i.SubscriptionId))
            .ToDictionaryAsync(i => i.SubscriptionId, ct);
        var ids = invoices.Values.Select(i => i.Id).ToArray();
        var settled = await db.PaymentLedgers.AsNoTracking().Where(p => ids.Contains(p.InvoiceId) && p.Outcome == "Succeeded")
            .OrderByDescending(p => p.OccurredAt).Select(p => new { p.InvoiceId, p.Id }).ToListAsync(ct);
        var methods = settled.GroupBy(p => p.InvoiceId)
            .ToDictionary(g => g.Key, g => InvoicePaymentMethods.FromReference(g.First().Id));
        var pending = await PendingPaymentsAsync(invoices.Values.Where(i => i.Status == "Issued").Select(i => i.Id).ToArray(), ct);
        var actorIds = visits.Values.Select(v => v.CollectorId).Concat(readings.Values.Select(r => r.CreatedBy)).Distinct().ToArray();
        var actors = await db.Users.AsNoTracking().Where(u => actorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? u.UserName ?? "", ct);

        return View(new CollectionsViewModel(period, areaNames, active.Select(s =>
        {
            var visit = visits.GetValueOrDefault(s.Id);
            var reading = s.Meter is { } meter ? readings.GetValueOrDefault(meter.Id) : null;
            var collector = visit?.CollectorId ?? (reading?.PhotoFileName is not null ? reading.CreatedBy : null);
            var invoice = invoices.GetValueOrDefault(s.Id);
            return new CollectionRow(s, visit, reading, collector is null ? null : actors.GetValueOrDefault(collector), invoice,
                invoice is null ? null : methods.GetValueOrDefault(invoice.Id), invoice is not null && pending.Contains(invoice.Id));
        }).ToList()));
    }

    [Authorize(Roles = "Collector"), HttpPost]
    public async Task<IActionResult> MarkPhoto(string id, string period, CancellationToken ct)
    {
        if (!scope.IsCollector) return Forbid();
        string? manager = null;
        if (await ExecuteAsync(async () => manager = await service.MarkPhotoCollectedAsync(id, period, ActorId, ct)))
        {
            await NotifyAsync(manager, "CollectorPhotoChecked", ct);
            TempData["Success"] = "Photo collection checked for this month.";
        }
        else
            FlashErrors();
        return RedirectToAction(nameof(Index), new { period });
    }

    [Authorize(Roles = "Collector"), HttpGet]
    public async Task<IActionResult> Cash(string id, CancellationToken ct)
    {
        if (!scope.IsCollector) return Forbid();
        var invoice = await FindInvoiceAsync(id, ct);
        if (invoice is null) return NotFound();
        if (invoice.Status == "Paid") return RedirectToAction(nameof(Receipt), new { id });
        var pending = await PendingPaymentsAsync([id], ct);
        return View(new CashConfirmationViewModel(await documents.CreateAsync(invoice, ct), invoice.Version, pending.Contains(id)));
    }

    [Authorize(Roles = "Collector"), HttpPost, ActionName(nameof(Cash))]
    public async Task<IActionResult> ConfirmCash(string id, long version, bool cashReceived, CancellationToken ct)
    {
        if (!scope.IsCollector) return Forbid();
        var existing = await FindInvoiceAsync(id, ct);
        if (existing is null) return NotFound();
        Invoice? invoice = null;
        if (!await ExecuteAsync(async () => invoice = await service.RecordCashAsync(id, version, ActorId, cashReceived, ct)))
        {
            FlashErrors();
            return RedirectToAction(nameof(Cash), new { id });
        }
        await NotifyAsync(invoice!.ManagerId, "CashPaymentRecorded", ct);
        TempData["Success"] = "Cash payment recorded. The paid invoice is ready to give to the subscriber.";
        return RedirectToAction(nameof(Receipt), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(string id, CancellationToken ct)
    {
        var invoice = await FindInvoiceAsync(id, ct);
        return invoice is null ? NotFound() : View(await documents.CreateAsync(invoice, ct));
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(string id, CancellationToken ct)
    {
        var invoice = await FindInvoiceAsync(id, ct);
        if (invoice is null) return NotFound();
        var document = await documents.CreateAsync(invoice, ct);
        return File(pdf.Render(document), "application/pdf", document.FileName);
    }

    private Task<Invoice?> FindInvoiceAsync(string id, CancellationToken ct) =>
        db.Invoices.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, ct);

    private async Task NotifyAsync(string? manager, string change, CancellationToken ct)
    {
        try { await hub.Clients.Groups("admins", "manager:" + manager).SendAsync("dataChanged", change, ct); }
        catch (Exception ex) { logger.LogWarning(ex, "Collection saved but the live refresh failed."); }
    }

    private async Task<HashSet<string>> PendingPaymentsAsync(string[] ids, CancellationToken ct)
    {
        if (ids.Length == 0) return [];
        var active = await residentDb.CardCheckouts.AsNoTracking()
            .Where(c => c.ActiveInvoiceId != null && ids.Contains(c.ActiveInvoiceId)).Select(c => c.InvoiceId).ToListAsync(ct);
        var unposted = await residentDb.PaymentAttempts.AsNoTracking()
            .Where(p => p.SuccessfulInvoiceId != null && ids.Contains(p.SuccessfulInvoiceId)).Select(p => p.InvoiceId).ToListAsync(ct);
        return active.Concat(unposted).ToHashSet();
    }
}
