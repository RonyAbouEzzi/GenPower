using GenPower.Admin.Models.Entities;
using GenPower.Documents;

namespace GenPower.Admin.ViewModels;

public sealed class CollectorAreasViewModel
{
    public string CollectorId { get; set; } = "";
    public string CollectorName { get; set; } = "";
    public string[] AreaIds { get; set; } = [];
    public IReadOnlyList<Area> Areas { get; set; } = [];
}

public sealed record CollectionRow(Subscription Subscription, CollectorMeterVisit? Visit, MeterReading? Reading,
    string? CollectedBy, Invoice? Invoice, string? PaymentMethod, bool OnlinePending)
{
    public bool NeedsPhoto => Subscription.BillingType == "Metered" && Subscription.Meter is not null;
    public bool PhotoCollected => Visit is not null || Reading?.PhotoFileName is not null;
}

public sealed record CollectionsViewModel(string Period, IReadOnlyList<string> AreaNames, IReadOnlyList<CollectionRow> Rows);

public sealed record CashConfirmationViewModel(InvoiceDocument Invoice, long Version, bool OnlinePending);
