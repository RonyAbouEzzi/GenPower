using GenPower.Client.Models.Entities;
using GenPower.Client.Infrastructure;
namespace GenPower.Client.Repositories;

public interface IClientRepository
{
    Task<CustomerProfile?> ProfileAsync(string customerId, CancellationToken ct = default);
    Task<SubscriptionCopy?> SubscriptionAsync(string customerId, CancellationToken ct = default);
    Task<List<AreaCopy>> AreasAsync(CancellationToken ct = default);
    Task<List<GeneratorCopy>> GeneratorsAsync(double? latitude, double? longitude, CancellationToken ct = default);
    Task<bool> LocationLockedAsync(string customerId, CancellationToken ct = default);
    Task<List<PlanCopy>> PlansAsync(CancellationToken ct = default);
    Task<PlanCopy?> PlanAsync(string id, CancellationToken ct = default);
    Task<Dictionary<string, string>> PlanNamesAsync(CancellationToken ct = default);
    Task<(PageResult<PlanChangeRequest> Listing, bool AwaitingApproval)> RequestsPageAsync(string customerId,
        string term, string[] matchingPlanIds, int page, CancellationToken ct);
    IQueryable<InvoiceCopy> InvoiceRecords(string customerId);
    IQueryable<PaymentAttempt> PaymentRecords(string customerId);
    IQueryable<MeterReadingCopy> ReadingRecords(string customerId);
    Task<List<PlanChangeRequest>> RequestsAsync(string customerId, CancellationToken ct = default);
    Task<PlanChangeRequest?> RequestAsync(string id, string customerId, CancellationToken ct = default);
    Task<List<InvoiceCopy>> InvoicesAsync(string customerId, CancellationToken ct = default);
    Task<InvoiceCopy?> InvoiceAsync(string id, string customerId, CancellationToken ct = default);
    Task<List<PaymentAttempt>> PaymentsAsync(string customerId, CancellationToken ct = default);
    Task<List<MeterReadingCopy>> ReadingsAsync(string customerId, CancellationToken ct = default);
    void AddRequest(PlanChangeRequest request);
    void RemoveRequest(PlanChangeRequest request);
    void AddPayment(PaymentAttempt payment);
    Task SaveAsync(CancellationToken ct = default);
}
