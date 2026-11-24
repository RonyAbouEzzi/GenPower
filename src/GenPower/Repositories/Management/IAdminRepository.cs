using GenPower.Admin.Models.Entities;
namespace GenPower.Admin.Repositories;

public interface IAdminRepository
{
    Task<List<Generator>> GeneratorsAsync(CancellationToken ct = default);
    Task<List<Plan>> PlansAsync(CancellationToken ct = default);
    Task<List<Customer>> CustomersAsync(CancellationToken ct = default);
    IQueryable<Subscription> SubscriptionRecords();
    IQueryable<PlanChangeRequest> RequestRecords();
    IQueryable<MeterReading> ReadingRecords();
    IQueryable<Invoice> InvoiceRecords();
    Task<List<Subscription>> SubscriptionsAsync(CancellationToken ct = default);
    Task<Subscription?> SubscriptionAsync(string id, CancellationToken ct = default);
    Task<List<PlanChangeRequest>> RequestsAsync(CancellationToken ct = default);
    Task<List<MeterReading>> ReadingsAsync(CancellationToken ct = default);
    Task<List<Invoice>> InvoicesAsync(CancellationToken ct = default);
    Task<Generator> LockGeneratorAsync(string id, CancellationToken ct);
    Task<Subscription> LockSubscriptionAsync(string id, CancellationToken ct);
    Task<Meter> LockMeterAsync(string id, CancellationToken ct);
    Task SaveAsync(CancellationToken ct = default);
}
