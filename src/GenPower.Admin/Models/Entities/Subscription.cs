using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class Subscription
{
    public string? ManagerId
    {
        get; set;
    }

    public string Id { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public string GeneratorId { get; set; } = null!;

    public string PlanId { get; set; } = null!;

    public int Amps
    {
        get; set;
    }

    public string BillingType { get; set; } = null!;

    public string Status { get; set; } = null!;

    public long Version
    {
        get; set;
    }

    public virtual Customer Customer { get; set; } = null!;

    public virtual Generator Generator { get; set; } = null!;

    public virtual Meter? Meter
    {
        get; set;
    }

    public virtual ICollection<MeterReading> MeterReadings { get; set; } = new List<MeterReading>();

    public virtual Plan Plan { get; set; } = null!;

    public virtual ICollection<PlanChangeRequest> PlanChangeRequests { get; set; } = new List<PlanChangeRequest>();
}
