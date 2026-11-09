using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class MeterReadingCopy
{
    public string Id { get; set; } = null!;

    public string MeterId { get; set; } = null!;

    public string MeterNumber { get; set; } = null!;

    public string SubscriptionId { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public string Period { get; set; } = null!;

    public decimal Value
    {
        get; set;
    }

    public decimal PreviousValue
    {
        get; set;
    }

    public DateTime RecordedAt
    {
        get; set;
    }

    public long Version
    {
        get; set;
    }
}
