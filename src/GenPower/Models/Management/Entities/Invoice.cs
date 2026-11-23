using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class Invoice
{
    public decimal Maintenance
    {
        get; set;
    }

    public string? CustomerName
    {
        get; set;
    }

    public string? ManagerId
    {
        get; set;
    }

    public string GeneratorId { get; set; } = null!;

    public string Id { get; set; } = null!;

    public string SubscriptionId { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public string Period { get; set; } = null!;

    public string BillingType { get; set; } = null!;

    public string PlanName { get; set; } = null!;

    public int Amps
    {
        get; set;
    }

    public string? MeterId
    {
        get; set;
    }

    public string? MeterNumber
    {
        get; set;
    }

    public decimal? PreviousReading
    {
        get; set;
    }

    public decimal? CurrentReading
    {
        get; set;
    }

    public decimal? Consumption
    {
        get; set;
    }

    public decimal? UnitPrice
    {
        get; set;
    }

    public decimal? FixedAmount
    {
        get; set;
    }

    public decimal Total
    {
        get; set;
    }

    public decimal PaidAmount
    {
        get; set;
    }

    public string Currency { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime IssuedAt
    {
        get; set;
    }

    public DateTime DueDate
    {
        get; set;
    }

    public long Version
    {
        get; set;
    }

    public virtual ICollection<PaymentLedger> PaymentLedgers { get; set; } = new List<PaymentLedger>();
}
