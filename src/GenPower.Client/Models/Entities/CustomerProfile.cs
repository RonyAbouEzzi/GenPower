using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class CustomerProfile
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

    public string Phone { get; set; } = null!;

    public string Address { get; set; } = null!;

    public long Version
    {
        get; set;
    }
}
