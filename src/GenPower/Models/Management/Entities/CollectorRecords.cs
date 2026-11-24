namespace GenPower.Admin.Models.Entities;

public sealed class CollectorArea
{
    public required string CollectorId { get; set; }
    public required string AreaId { get; set; }
}

public sealed class CollectorSubscriber
{
    public string CollectorId { get; set; } = null!;
    public string SubscriptionId { get; set; } = null!;
    public string CustomerId { get; set; } = null!;
    public string AreaId { get; set; } = null!;
}

public sealed class CollectorInvoice
{
    public string CollectorId { get; set; } = null!;
    public string InvoiceId { get; set; } = null!;
    public string SubscriptionId { get; set; } = null!;
    public string CustomerId { get; set; } = null!;
}

public sealed class CollectorMeterVisit
{
    public required string SubscriptionId { get; set; }
    public required string Period { get; set; }
    public required string ManagerId { get; set; }
    public required string CollectorId { get; set; }
    public DateTime CollectedAt { get; set; }
}
