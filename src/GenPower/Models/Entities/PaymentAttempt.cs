using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class PaymentAttempt
{
    public string Id { get; set; } = null!;

    public string InvoiceId { get; set; } = null!;

    public string CustomerId { get; set; } = null!;

    public string TransactionId { get; set; } = null!;

    public decimal Amount
    {
        get; set;
    }

    public string Currency { get; set; } = null!;

    public string Outcome { get; set; } = null!;

    public string? SuccessfulInvoiceId
    {
        get; set;
    }

    public DateTime CreatedAt
    {
        get; set;
    }
}
