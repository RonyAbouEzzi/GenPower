using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class OutboxMessage
{
    public string Id { get; set; } = null!;

    public string MessageType { get; set; } = null!;

    public string RoutingKey { get; set; } = null!;

    public string Payload { get; set; } = null!;

    public DateTime CreatedAt
    {
        get; set;
    }

    public DateTime? PublishedAt
    {
        get; set;
    }

    public int Attempts
    {
        get; set;
    }

    public DateTime? NextAttemptAt { get; set; }
    public DateTime? DeadLetteredAt { get; set; }

    public string? LastError
    {
        get; set;
    }
}
