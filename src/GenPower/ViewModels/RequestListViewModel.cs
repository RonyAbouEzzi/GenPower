using GenPower.Client.Models.Entities;
namespace GenPower.Client.ViewModels;

public sealed record RequestListViewModel(List<PlanChangeRequest> Requests, Dictionary<string, string> PlanNames,
    bool HasSubscription, SubscriptionCopy? Subscription = null, PlanCopy? CurrentPlan = null);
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
