using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class PaymentLedger
{
    public string Id { get; set; } = null!;

    public string PaymentAttemptId { get; set; } = null!;

    public string InvoiceId { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public decimal Amount
    {
        get; set;
    }

    public string Currency { get; set; } = null!;

    public string Outcome { get; set; } = null!;

    public DateTime OccurredAt
    {
        get; set;
    }

    public virtual Invoice Invoice { get; set; } = null!;
}
