using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class PlanCopy
{
    public string? ImageUrl
    {
        get; set;
    }

    public decimal Maintenance
    {
        get; set;
    }

    public string? ManagerId
    {
        get; set;
    }

    public string? GeneratorId { get; set; }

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
}
