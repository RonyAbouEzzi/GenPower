namespace GenPower.Contracts;

public sealed record CustomerProfileUpdated(string CustomerId, string FullName, string Email, string Phone, string Address, long Version, string? AreaId = null, double? Latitude = null, double? Longitude = null);
public sealed record PlanChangeRequested(string RequestId, string CustomerId, string? SubscriptionId, string RequestedPlanId, string Reason, DateTime SubmittedAt, string Action = "Change", string? GeneratorId = null);
public sealed record PaymentResultRecorded(string PaymentAttemptId, string TransactionId, string InvoiceId, string CustomerId, decimal Amount, string Currency, string Outcome, DateTime OccurredAt);
public sealed record PlanSnapshot(string Id, string Name, string BillingType, int Amps, decimal? PricePerKwh, decimal? FixedMonthlyAmount, bool IsActive, string? ManagerId = null, decimal Maintenance = 0, string? ImageUrl = null, string? GeneratorId = null);
public sealed record PlanCatalogueUpdated(long CatalogueVersion, IReadOnlyList<PlanSnapshot> Plans, IReadOnlyList<AreaSnapshot>? Areas = null, IReadOnlyList<GeneratorSnapshot>? Generators = null);
public sealed record SubscriptionUpdated(string SubscriptionId, string CustomerId, string GeneratorId, string GeneratorName,
    string PlanId, string PlanName, int Amps, string BillingType, decimal? PricePerKwh, decimal? FixedMonthlyAmount,
    string? MeterId, string? MeterNumber, string Status, long Version, decimal Maintenance = 0);
public sealed record PlanChangeDecided(string RequestId, string CustomerId, string Outcome, string Reason, DateTime DecidedAt, long Version);
public sealed record MeterReadingPosted(string ReadingId, string MeterId, string MeterNumber, string SubscriptionId,
    string CustomerId, string Period, decimal Value, decimal PreviousValue, DateTime RecordedAt, long Version);
public sealed record InvoiceUpdated(string InvoiceId, string SubscriptionId, string CustomerId, string Period, string BillingType,
    string PlanName, int Amps, string? MeterId, string? MeterNumber, decimal? PreviousReading, decimal? CurrentReading,
    decimal? Consumption, decimal? UnitPrice, decimal? FixedAmount, decimal Total, decimal PaidAmount, string Currency,
    string Status, DateTime IssuedAt, DateTime DueDate, long Version, decimal Maintenance = 0);

public sealed record AreaSnapshot(string Id, string Name, bool IsActive, double? Latitude = null, double? Longitude = null, int? RadiusMeters = null);
public sealed record GeneratorSnapshot(string Id, string Name, string Location, string? ManagerId, string ManagerName, int CapacityAmps, int AvailableAmps, bool IsActive, IReadOnlyList<string> AreaIds);
