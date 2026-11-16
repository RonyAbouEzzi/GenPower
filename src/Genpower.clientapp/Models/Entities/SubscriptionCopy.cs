using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class SubscriptionCopy
{
    public decimal Maintenance
    {
        get; set;
    }

    public string Id { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public string GeneratorId { get; set; } = null!;

    public string GeneratorName { get; set; } = null!;

    public string PlanId { get; set; } = null!;

    public string PlanName { get; set; } = null!;

    public int Amps
    {
        get; set;
    }

    public string BillingType { get; set; } = null!;

    public decimal? PricePerKwh
    {
        get; set;
    }

    public decimal? FixedMonthlyAmount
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

    public string Status { get; set; } = null!;

    public long Version
    {
        get; set;
    }
}
