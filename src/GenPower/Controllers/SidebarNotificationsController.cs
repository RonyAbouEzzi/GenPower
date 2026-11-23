using GenPower.Client.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class SidebarNotificationsController(ClientDbContext db) : OperationController
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index([FromQuery] Dictionary<string, long>? seen, string? viewing, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var asOf = now.ToUnixTimeMilliseconds();
        var resident = ActorId;

        long Since(string section, long latest) => viewing != section && seen is not null
            && seen.TryGetValue(section, out var previous) && previous >= 0 && previous <= latest ? previous : latest;

        var readingsSince = DateTimeOffset.FromUnixTimeMilliseconds(Since("readings", asOf)).UtcDateTime;
        var paymentsSince = DateTimeOffset.FromUnixTimeMilliseconds(Since("payments", asOf)).UtcDateTime;
        var requestsSince = DateTimeOffset.FromUnixTimeMilliseconds(Since("requests", asOf)).UtcDateTime;
        var catalogueVersion = await db.CatalogueStates.Where(s => s.Id == 1).Select(s => s.Version).SingleOrDefaultAsync(ct);
        var profileVersion = await db.CustomerProfiles.Where(p => p.Id == resident).Select(p => p.Version).SingleOrDefaultAsync(ct);

        var counts = new Dictionary<string, int>
        {
            ["readings"] = await db.MeterReadingCopies.CountAsync(r => r.CustomerId == resident && r.RecordedAt > readingsSince, ct),
            ["billing"] = await db.InvoiceCopies.CountAsync(i => i.CustomerId == resident && i.Status != "Paid" && i.Total > i.PaidAmount
                && !db.PaymentAttempts.Any(p => p.CustomerId == resident && p.SuccessfulInvoiceId == i.Id), ct),
            ["catalogue"] = Since("catalogue", catalogueVersion) < catalogueVersion ? 1 : 0,
            ["requests"] = await db.PlanChangeRequests.CountAsync(r => r.CustomerId == resident
                && (r.Status == "Submitted" || r.DecidedAt > requestsSince), ct),
            ["payments"] = await db.PaymentAttempts.CountAsync(p => p.CustomerId == resident && p.CreatedAt > paymentsSince, ct),
            ["profile"] = Since("profile", profileVersion) < profileVersion ? 1 : 0
        };
        counts["overview"] = counts.Values.Sum();

        return Json(new { asOf, counts, markers = new { catalogue = catalogueVersion, profile = profileVersion } });
    }
}
