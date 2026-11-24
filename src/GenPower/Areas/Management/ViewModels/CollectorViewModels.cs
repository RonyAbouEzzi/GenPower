using GenPower.Admin.Models.Entities;
using GenPower.Client.Infrastructure;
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
    public bool NeedsPhoto => Subscription.Status == "Active" && Subscription.BillingType == "Metered" && Subscription.Meter is not null;
    public bool PhotoCollected => Visit is not null || Reading?.PhotoFileName is not null;
    public string PhotoStatus => !NeedsPhoto ? "NotRequired" : PhotoCollected ? "Collected" : "Missing";
    public string? CollectedById => Visit?.CollectorId ?? (Reading?.PhotoFileName is not null ? Reading.CreatedBy : null);
}

public sealed record CollectionsViewModel(string Period, IReadOnlyList<string> AreaNames, IReadOnlyList<CollectionRow> Rows)
{
    public string Status { get; init; } = "all";
    public PageInfo PageInfo { get; init; } = new(1, 0);
    public int MatchingSubscribers { get; init; }
    public int PhotosNeeded { get; init; }
    public int PhotosCollected { get; init; }
}

public sealed record CashConfirmationViewModel(InvoiceDocument Invoice, long Version, bool OnlinePending);
