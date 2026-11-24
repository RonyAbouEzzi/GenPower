using System.ComponentModel.DataAnnotations;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Services;
using GenPower.Client.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace GenPower.Admin.ViewModels;

public sealed class InvoiceFilterViewModel
{
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")]
    public string Period { get; set; } = BillingRules.CurrentPeriod;
    [Required, RegularExpression("^(All|Fixed|Metered)$")]
    public string BillingType { get; set; } = "All";
    [StringLength(255)]
    public string? CustomerId
    {
        get; set;
    }
    [BindNever] public List<Customer> Customers { get; set; } = [];
    [BindNever] public List<Invoice> Invoices { get; set; } = [];
    [BindNever] public PageInfo PageInfo { get; set; } = new(1, 0);
}
public sealed class MonthlyPriceEditViewModel
{
    [Required, StringLength(36)] public string PlanId { get; set; } = "";
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")]
    public string Period { get; set; } = BillingRules.CurrentPeriod;
    [Range(typeof(decimal), "0.0001", "1000000")]
    public decimal Price
    {
        get; set;
    }
    [Range(typeof(decimal), "0", "1000000")]
    public decimal Maintenance
    {
        get; set;
    }
    [Required, Range(1, long.MaxValue)]
    public long? PlanVersion
    {
        get; set;
    }
    [Range(0, long.MaxValue)]
    public long Version
    {
        get; set;
    }
}
public sealed record MonthlyPriceRow(string PlanId, string Name, string BillingType, int Amps, decimal Price, long Version, decimal Maintenance = 0, long PlanVersion = 0);
public sealed record MonthlyPricesViewModel(string Period, List<MonthlyPriceRow> Rows);
public sealed record InvoiceBatchResult(int Generated, int AlreadyIssued, int AwaitingReading, int Inactive)
{
    public string Summary => $"{Generated} invoice(s) generated; {AlreadyIssued} already issued; {AwaitingReading} awaiting a confirmed reading; {Inactive} inactive connection(s) skipped.";
}
public sealed class ReadingListViewModel
{
    public string Period { get; set; } = BillingRules.CurrentPeriod;
    public string Status { get; set; } = "all";
    public IReadOnlyList<ReadingListRow> MonthRows { get; set; } = [];
    public IReadOnlyList<ReadingListRow> SearchRows { get; set; } = [];
    public IReadOnlyList<ReadingListRow> Rows { get; set; } = [];
    public PageInfo PageInfo { get; set; } = new(1, 0);
    public HashSet<string> EditableIds { get; set; } = [];
}

public sealed record ReadingListRow(string Status, MeterReading? Reading, Subscription? Subscription)
{
    public const string Missing = "Missing";
    public const string NotRequired = "NotRequired";

    public string SubscriberName => Reading?.CustomerName ?? Subscription?.Customer.FullName ?? "Resident";
    public string? MeterNumber => Reading?.MeterNumber ?? Reading?.Meter.MeterNumber ?? Subscription?.Meter?.MeterNumber;
}
