using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class Generator
{
    public string? ManagerId
    {
        get; set;
    }

    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string Location { get; set; } = null!;

    public int CapacityAmps
    {
        get; set;
    }

    public int AllocatedAmps
    {
        get; set;
    }

    public bool IsActive
    {
        get; set;
    }

    public long Version
    {
        get; set;
    }

    public virtual ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
}
