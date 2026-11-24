using GenPower.Admin.Data;
using GenPower.Admin.Fuel;
using GenPower.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Admin.Controllers;

[Area("Management")]
[Authorize(Roles = "Admin,Manager,Staff,Collector")]
public sealed class SidebarNotificationsController(AdminDbContext db, FuelDbContext fuel, FuelService fuelService) : OperationController
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index([FromQuery] Dictionary<string, long>? seen, string? viewing, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var actor = ActorId;
        var admin = User.IsInRole("Admin");
        var canManage = admin || User.IsInRole("Manager");
        var canOperate = canManage || User.IsInRole("Staff");
        var counts = new Dictionary<string, int>();

        DateTime Since(string section) => DateTimeOffset.FromUnixTimeMilliseconds(
            viewing != section && seen is not null && seen.TryGetValue(section, out var previous) && previous > 0 && previous <= now
                ? previous : now).UtcDateTime;

        var readingsSince = Since("readings");
        counts["readings"] = await db.MeterReadings.CountAsync(r =>
            r.Status == "Draft" && (canOperate || r.CreatedBy == actor) || r.CreatedAt > readingsSince
                || db.AuditLogs.Any(a => a.EntityId == r.Id && a.CreatedAt > readingsSince
                    && (a.Action == "ReadingConfirmed" || a.Action == "ReadingCorrected")), ct);

        if (canOperate)
        {
            counts["billing"] = await CountInvoiceChangesAsync(Since("billing"), ct);
            counts["reports"] = await CountInvoiceChangesAsync(Since("reports"), ct);

            var requestsSince = Since("requests");
            counts["requests"] = await db.PlanChangeRequests.CountAsync(r => r.Status == "Pending"
                || r.SubmittedAt > requestsSince || r.DecidedAt > requestsSince, ct);

            var subscribersSince = Since("subscribers");
            counts["subscribers"] = await db.Subscriptions.CountAsync(s =>
                db.AuditLogs.Any(a => a.CreatedAt > subscribersSince &&
                    (a.Action == "SubscriptionActivated" && a.EntityId == s.Id
                        || a.Action == nameof(CustomerProfileUpdated) && a.EntityId == s.CustomerId))
                || db.PlanChangeRequests.Any(r => r.CustomerId == s.CustomerId && r.Status == "Approved"
                    && r.DecidedAt > subscribersSince), ct);
        }

        if (canManage)
        {
            var generatorsSince = Since("generators");
            counts["generators"] = await db.AuditLogs.Where(a => a.CreatedAt > generatorsSince &&
                (a.Action == "GeneratorSaved" && db.Generators.Any(g => g.Id == a.EntityId)
                    || a.Action == "GeneratorDeleted" && (admin || a.Actor == actor)))
                .Select(a => a.EntityId).Distinct().CountAsync(ct);

            var catalogueSince = Since("catalogue");
            counts["catalogue"] = await db.AuditLogs.Where(a => a.CreatedAt > catalogueSince &&
                ((a.Action == "PlanSaved" || a.Action == "MonthlyPriceSaved") && db.Plans.Any(p => p.Id == a.EntityId)
                    || a.Action == "PlanDeleted" && (admin || a.Actor == actor)))
                .Select(a => a.EntityId).Distinct().CountAsync(ct);

            var teamSince = Since("team");
            var managerId = db.CurrentManagerId;
            counts["team"] = await db.AuditLogs.Where(a => a.CreatedAt > teamSince && a.Action == "TeamAccountCreated"
                && db.Users.Any(u => u.Id == a.EntityId && (admin || managerId != null && u.ManagerId == managerId)))
                .Select(a => a.EntityId).Distinct().CountAsync(ct);

            var areasSince = Since("areas");
            counts["areas"] = await db.AuditLogs.Where(a => a.CreatedAt > areasSince && a.Action == "AreaSaved"
                && db.Areas.Any(area => area.Id == a.EntityId)).Select(a => a.EntityId).Distinct().CountAsync(ct);

            var fuelSince = Since("fuel");
            counts["fuel"] = await fuelService.Orders.CountAsync(o => o.Status == "Queued" || o.CancellationStatus == "Requested"
                || o.DeliveredLitres > o.AcknowledgedLitres || o.CreatedAt > fuelSince
                || fuel.History.Any(h => h.OrderId == o.Id && h.CreatedAt > fuelSince), ct);
            if (await fuel.Prices.AnyAsync(price => price.EffectiveAt > fuelSince && price.EffectiveAt <= DateTime.UtcNow, ct))
                counts["fuel"]++;
        }

        if (admin)
        {
            var messagesSince = Since("messages");
            var incoming = db.MessageLogs.Where(m => m.CreatedAt > messagesSince && m.MessageId != null).Select(m => m.MessageId!);
            counts["messages"] = await db.OutboxMessages.Where(m => m.PublishedAt == null).Select(m => m.Id)
                .Union(incoming).CountAsync(ct);
        }

        counts["overview"] = counts.Values.Sum();
        return Json(new { asOf = now, counts });
    }

    private Task<int> CountInvoiceChangesAsync(DateTime since, CancellationToken ct) =>
        db.Invoices.CountAsync(i => i.IssuedAt > since || db.PaymentLedgers.Any(p => p.InvoiceId == i.Id && p.OccurredAt > since)
            || db.AuditLogs.Any(a => a.EntityId == i.Id && a.Action == nameof(PaymentResultRecorded) && a.CreatedAt > since), ct);
}
