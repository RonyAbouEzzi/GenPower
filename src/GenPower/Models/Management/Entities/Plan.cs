using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class Plan
{
    public string? ImageUrl
    {
        get; set;
    }

    public long Version { get; set; } = 1;

    public decimal Maintenance
    {
        get; set;
    }

    public string? ManagerId
    {
        get; set;
    }

    public string? GeneratorId { get; set; }
    public Generator? Generator { get; set; }

    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string BillingType { get; set; } = null!;

    public int Amps
    {
        get; set;
    }

    public decimal? PricePerKwh
    {
        get; set;
    }

    public decimal? FixedMonthlyAmount
    {
        get; set;
    }

    public bool IsActive
    {
        get; set;
    }

    public virtual ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
}
