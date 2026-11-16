using System;
using System.Collections.Generic;

namespace GenPower.Client.Models.Entities;

public partial class MessageLog
{
    public long Id
    {
        get; set;
    }

    public string? MessageId
    {
        get; set;
    }

    public string MessageType { get; set; } = null!;

    public string Direction { get; set; } = null!;

    public string Status { get; set; } = null!;

    public string? Detail
    {
        get; set;
    }

    public DateTime CreatedAt
    {
        get; set;
    }
}
