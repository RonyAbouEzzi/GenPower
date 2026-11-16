using GenPower.Client.Models.Entities;
namespace GenPower.Client.ViewModels;

public sealed class PlanCatalogueViewModel
{
    public string BillingType { get; set; } = "All";
    public string? DraftId
    {
        get; set;
    }
    public bool HasLocation
    {
        get; set;
    }
    public string LocationLabel { get; set; } = "";
    public SubscriptionCopy? Subscription
    {
        get; set;
    }
    public bool AwaitingApproval
    {
        get; set;
    }
    public List<GeneratorPlansViewModel> Groups { get; set; } = [];
    public int OfferCount => Groups.Sum(g => g.Offers.Count);
}
public sealed record GeneratorPlansViewModel(GeneratorCopy Generator, List<PlanOfferViewModel> Offers);
public sealed record PlanOfferViewModel(PlanCopy Plan, GeneratorCopy Generator,
    bool IsCurrent, bool DifferentConnection, bool HasCapacity, bool AwaitingApproval)
{
    public bool CanChoose => !IsCurrent && !DifferentConnection && HasCapacity && !AwaitingApproval;
    public string Availability => IsCurrent ? "Your active plan" : AwaitingApproval ? "Awaiting a decision"
        : DifferentConnection ? "A different connection" : !HasCapacity ? "Capacity currently unavailable" : "Covers your location";
}
