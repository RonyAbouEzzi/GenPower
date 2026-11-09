using System;
using System.Collections.Generic;

namespace GenPower.Admin.Models.Entities;

public partial class AuditLog
{
    public long Id
    {
        get; set;
    }

    public string Actor { get; set; } = null!;

    public string Action { get; set; } = null!;

    public string EntityId { get; set; } = null!;

    public string Detail { get; set; } = null!;

    public DateTime CreatedAt
    {
        get; set;
    }
}
