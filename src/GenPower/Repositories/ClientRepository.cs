using GenPower.Client.Data;
using GenPower.Client.Models.Entities;
using GenPower.Client.Infrastructure;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Repositories;

public sealed class ClientRepository(ClientDbContext db) : IClientRepository
{
    public Task<CustomerProfile?> ProfileAsync(string id, CancellationToken ct = default) => db.CustomerProfiles.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<SubscriptionCopy?> SubscriptionAsync(string id, CancellationToken ct = default) => db.SubscriptionCopies.SingleOrDefaultAsync(x => x.CustomerId == id, ct);
    public Task<List<AreaCopy>> AreasAsync(CancellationToken ct = default) => db.AreaCopies.AsNoTracking().Where(a => a.IsActive).OrderBy(a => a.Name).ToListAsync(ct);
    public async Task<List<GeneratorCopy>> GeneratorsAsync(double? latitude, double? longitude, CancellationToken ct = default)
    {
        if (!GenPower.Contracts.Geography.ValidPoint(latitude, longitude))
            return [];
        var circles = await db.AreaCopies.AsNoTracking().Where(a => a.IsActive && a.Latitude != null && a.Longitude != null && a.RadiusMeters != null).ToListAsync(ct);
        var ids = circles.Where(a => GenPower.Contracts.Geography.Contains(a.Latitude, a.Longitude, a.RadiusMeters, latitude, longitude)).Select(a => a.Id).ToArray();
        if (ids.Length == 0)
            return [];
        return await db.GeneratorCopies.AsNoTracking().Where(g => g.IsActive && db.GeneratorAreaCopies.Any(c => c.GeneratorId == g.Id && ids.Contains(c.AreaId))).OrderBy(g => g.Name).ToListAsync(ct);
    }
    public async Task<bool> LocationLockedAsync(string id, CancellationToken ct = default)
    {
        if (await db.SubscriptionCopies.AnyAsync(s => s.CustomerId == id && s.Status == "Active", ct)
            || await db.PlanChangeRequests.AnyAsync(r => r.CustomerId == id && r.Status == "Submitted", ct))
            return true;
        // A decision can arrive just before its subscription snapshot; keep the pin locked during that handover.
        var latest = await db.PlanChangeRequests.Where(r => r.CustomerId == id && r.Status == "Approved").OrderByDescending(r => r.DecidedAt).FirstOrDefaultAsync(ct);
        return latest is not null && latest.Action != "Cancel";
    }
    public Task<List<PlanCopy>> PlansAsync(CancellationToken ct = default) => db.PlanCopies.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.BillingType).ThenBy(x => x.Amps).ToListAsync(ct);
    public Task<PlanCopy?> PlanAsync(string id, CancellationToken ct = default) => db.PlanCopies.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
    public Task<Dictionary<string, string>> PlanNamesAsync(CancellationToken ct = default) => db.PlanCopies.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, ct);
    private IQueryable<PlanChangeRequest> RequestRecords(string id) => db.PlanChangeRequests.AsNoTracking().Where(x => x.CustomerId == id);
    public async Task<(PageResult<PlanChangeRequest> Listing, bool AwaitingApproval)> RequestsPageAsync(string id,
        string term, string[] matchingPlanIds, int page, CancellationToken ct)
    {
        var records = RequestRecords(id);
        var awaiting = await records.AnyAsync(r => r.Status == "Submitted", ct);
        if (term.Length != 0)
        {
            var awaitingTerm = ListSearch.Matches(term, "Awaiting approval");
            records = records.Where(r => matchingPlanIds.Contains(r.RequestedPlanId) || r.Status.Contains(term) ||
                r.Action.Contains(term) || awaitingTerm && r.Status == "Submitted");
        }
        var listing = await PageResult<PlanChangeRequest>.ReadAsync(records.OrderByDescending(r => r.SubmittedAt).ThenBy(r => r.Id), page, ct);
        return (listing, awaiting);
    }
    public Task<List<PlanChangeRequest>> RequestsAsync(string id, CancellationToken ct = default) => RequestRecords(id).OrderByDescending(x => x.SubmittedAt).ToListAsync(ct);
    public Task<PlanChangeRequest?> RequestAsync(string id, string customerId, CancellationToken ct = default) => db.PlanChangeRequests.SingleOrDefaultAsync(x => x.Id == id && x.CustomerId == customerId, ct);
    public IQueryable<InvoiceCopy> InvoiceRecords(string id) => db.InvoiceCopies.AsNoTracking().Where(x => x.CustomerId == id);
    public Task<List<InvoiceCopy>> InvoicesAsync(string id, CancellationToken ct = default) => InvoiceRecords(id).OrderByDescending(x => x.Period).ToListAsync(ct);
    public Task<InvoiceCopy?> InvoiceAsync(string id, string customerId, CancellationToken ct = default) => db.InvoiceCopies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.CustomerId == customerId, ct);
    public IQueryable<PaymentAttempt> PaymentRecords(string id) => db.PaymentAttempts.AsNoTracking().Where(x => x.CustomerId == id);
    public IQueryable<MeterReadingCopy> ReadingRecords(string id) => db.MeterReadingCopies.AsNoTracking().Where(x => x.CustomerId == id);
    public Task<List<PaymentAttempt>> PaymentsAsync(string id, CancellationToken ct = default) => PaymentRecords(id).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    public Task<List<MeterReadingCopy>> ReadingsAsync(string id, CancellationToken ct = default) => ReadingRecords(id).OrderByDescending(x => x.Period).ToListAsync(ct);
    public void AddRequest(PlanChangeRequest r) => db.PlanChangeRequests.Add(r);
    public void RemoveRequest(PlanChangeRequest r) => db.PlanChangeRequests.Remove(r);
    public void AddPayment(PaymentAttempt p) => db.PaymentAttempts.Add(p);
    public async Task SaveAsync(CancellationToken ct = default) => await db.SaveChangesAsync(ct);
}
