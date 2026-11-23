using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class PlanChangeRequest
{
    public string? GeneratorId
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

    public string Action { get; set; } = "Change";

    public string Id { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public string? SubscriptionId
    {
        get; set;
    }

    public string RequestedPlanId { get; set; } = null!;

    public string Reason { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime SubmittedAt
    {
        get; set;
    }

    public DateTime? DecidedAt
    {
        get; set;
    }

    public string? DecisionReason
    {
        get; set;
    }

    public long Version
    {
        get; set;
    }

    public virtual Subscription? Subscription
    {
        get; set;
    }
}
