using GenPower.Client.Models.Entities;
using GenPower.Client.Infrastructure;
namespace GenPower.Client.ViewModels;

public sealed record RequestListViewModel(PageResult<PlanChangeRequest> Listing, Dictionary<string, string> PlanNames,
    bool AwaitingApproval, SubscriptionCopy? Subscription, PlanCopy? CurrentPlan);
public sealed class CancelPlanViewModel
{
    [System.ComponentModel.DataAnnotations.Required] public string SubscriptionId { get; set; } = "";
    public long Version
    {
        get; set;
    }
    public bool Confirmed
    {
        get; set;
    }
    [System.ComponentModel.DataAnnotations.StringLength(500)]
    public string? Reason
    {
        get; set;
    }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public SubscriptionCopy? Subscription
    {
        get; set;
    }
}
