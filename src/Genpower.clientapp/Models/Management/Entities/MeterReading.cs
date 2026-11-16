using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class MeterReading
{
    public string? CustomerName
    {
        get; set;
    }
    public string? MeterNumber
    {
        get; set;
    }

    public string? ManagerId
    {
        get; set;
    }

    public string Id { get; set; } = null!;

    public string MeterId { get; set; } = null!;

    public string SubscriptionId { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public string Period { get; set; } = null!;

    public decimal Value
    {
        get; set;
    }

    public decimal? PreviousValue
    {
        get; set;
    }

    public string Status { get; set; } = null!;

    public string? PhotoFileName
    {
        get; set;
    }

    public decimal? OcrSuggestedValue
    {
        get; set;
    }

    public decimal? OcrConfidence
    {
        get; set;
    }

    public string OcrStatus { get; set; } = null!;

    public string CreatedBy { get; set; } = null!;

    public DateTime CreatedAt
    {
        get; set;
    }

    public long Version
    {
        get; set;
    }

    public virtual Meter Meter { get; set; } = null!;

    public virtual Subscription Subscription { get; set; } = null!;
}
