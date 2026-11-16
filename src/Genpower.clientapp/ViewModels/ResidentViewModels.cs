using System.ComponentModel.DataAnnotations;
using GenPower.Client.Models.Entities;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace GenPower.Client.ViewModels;

public sealed class ProfileViewModel
{
    [BindNever]
    public bool LocationLocked
    {
        get; set;
    }
    [Range(-90d, 90d)]
    public double? Latitude
    {
        get; set;
    }
    [Range(-180d, 180d)]
    public double? Longitude
    {
        get; set;
    }

    [Required, StringLength(120)] public string FullName { get; set; } = "";
    [Required, StringLength(30), Phone] public string Phone { get; set; } = "";
    [Required, StringLength(400)] public string Address { get; set; } = "";
    public long Version
    {
        get; set;
    }
}
public sealed class RequestViewModel
{
    [Required] public string GeneratorId { get; set; } = "";
    [BindNever]
    public string? AreaName
    {
        get; set;
    }
    [BindNever] public List<GeneratorCopy> AvailableGenerators { get; set; } = [];

    public string? Id
    {
        get; set;
    }
    [Required] public string RequestedPlanId { get; set; } = "";
    [Required, RegularExpression("^(Metered|Fixed)$")] public string BillingType { get; set; } = "Metered";
    [StringLength(500)]
    public string? Reason
    {
        get; set;
    }
    [BindNever]
    public bool HasSubscription
    {
        get; set;
    }
    [BindNever]
    public string? CurrentPlanName
    {
        get; set;
    }
    [BindNever] public List<PlanCopy> AvailablePlans { get; set; } = [];
    [BindNever]
    public PlanOfferViewModel? SelectedOffer
    {
        get; set;
    }
    [BindNever]
    public bool AwaitingApproval
    {
        get; set;
    }
}
public sealed class CheckoutViewModel
{
    [Required, StringLength(36)] public string InvoiceId { get; set; } = "";
    [Required] public string AttemptId { get; set; } = Guid.NewGuid().ToString();
    [BindNever]
    public bool Configured
    {
        get; set;
    }
    [BindNever]
    public InvoiceCopy? Invoice
    {
        get; set;
    }
}
public sealed record ResidentDashboard(CustomerProfile? Profile, SubscriptionCopy? Subscription,
    List<InvoiceCopy> Invoices, List<PlanChangeRequest> Requests, List<MeterReadingCopy> Readings);
