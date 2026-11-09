using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class Meter
{
    public string Id { get; set; } = null!;

    public string MeterNumber { get; set; } = null!;

    public string SubscriptionId { get; set; } = null!;

    public decimal InitialReading
    {
        get; set;
    }

    public decimal LastReading
    {
        get; set;
    }

    public string? LastReadingPeriod
    {
        get; set;
    }

    public long Version
    {
        get; set;
    }

    public virtual ICollection<MeterReading> MeterReadings { get; set; } = new List<MeterReading>();

    public virtual Subscription Subscription { get; set; } = null!;
}
