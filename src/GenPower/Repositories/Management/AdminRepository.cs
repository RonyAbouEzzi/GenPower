using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Services;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Repositories;

public sealed class AdminRepository(AdminDbContext db) : IAdminRepository
{
    public Task<List<Generator>> GeneratorsAsync(CancellationToken ct = default) => db.Generators.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);
    public Task<List<Plan>> PlansAsync(CancellationToken ct = default) => db.Plans.AsNoTracking().Include(x => x.Generator).OrderBy(x => x.BillingType).ThenBy(x => x.Amps).ToListAsync(ct);
    public Task<List<Customer>> CustomersAsync(CancellationToken ct = default) => db.Customers.AsNoTracking().OrderBy(x => x.FullName).ToListAsync(ct);
    public IQueryable<Subscription> SubscriptionRecords() => db.Subscriptions.AsNoTracking()
        .Include(x => x.Customer).Include(x => x.Plan).Include(x => x.Generator).Include(x => x.Meter);
    public Task<List<Subscription>> SubscriptionsAsync(CancellationToken ct = default) => SubscriptionRecords().OrderBy(x => x.Customer.FullName).ThenBy(x => x.Id).ToListAsync(ct);
    public Task<Subscription?> SubscriptionAsync(string id, CancellationToken ct = default) => db.Subscriptions.Include(x => x.Customer).Include(x => x.Plan).Include(x => x.Generator).Include(x => x.Meter).SingleOrDefaultAsync(x => x.Id == id, ct);
    public IQueryable<PlanChangeRequest> RequestRecords() => db.PlanChangeRequests.AsNoTracking();
    public IQueryable<MeterReading> ReadingRecords() => db.MeterReadings.AsNoTracking().Include(x => x.Meter);
    public IQueryable<Invoice> InvoiceRecords() => db.Invoices.AsNoTracking();
    public Task<List<PlanChangeRequest>> RequestsAsync(CancellationToken ct = default) => RequestRecords().OrderBy(x => x.Status != "Pending").ThenByDescending(x => x.SubmittedAt).ToListAsync(ct);
    public Task<List<MeterReading>> ReadingsAsync(CancellationToken ct = default) => ReadingRecords().OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    public Task<List<Invoice>> InvoicesAsync(CancellationToken ct = default) => InvoiceRecords().OrderByDescending(x => x.IssuedAt).ToListAsync(ct);
    public async Task<Generator> LockGeneratorAsync(string id, CancellationToken ct) =>
     (await db.Generators.FromSqlInterpolated($"SELECT * FROM generators WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Generator not found.");
    public async Task<Subscription> LockSubscriptionAsync(string id, CancellationToken ct) =>
     (await db.Subscriptions.FromSqlInterpolated($"SELECT * FROM subscriptions WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Subscription not found.");
    public async Task<Meter> LockMeterAsync(string id, CancellationToken ct) =>
     (await db.Meters.FromSqlInterpolated($"SELECT * FROM meters WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Meter not found.");
    public async Task SaveAsync(CancellationToken ct = default) => await db.SaveChangesAsync(ct);
}
