using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class Customer
{
    public double? Latitude
    {
        get; set;
    }
    public double? Longitude
    {
        get; set;
    }

    public string? AreaId
    {
        get; set;
    }

    public string Id { get; set; } = null!;

    public string FullName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public string Address { get; set; } = null!;

    public long Version
    {
        get; set;
    }

    public virtual Subscription? Subscription
    {
        get; set;
    }
}
