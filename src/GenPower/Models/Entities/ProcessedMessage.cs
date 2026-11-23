using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class ProcessedMessage
{
    public string Id { get; set; } = null!;

    public string MessageType { get; set; } = null!;

    public DateTime ProcessedAt
    {
        get; set;
    }
}
