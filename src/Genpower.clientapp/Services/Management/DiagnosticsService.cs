using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed record DiagnosticsResult(int Pending, int Failed, List<MessageLog> Logs, List<AuditLog> Audits);
public sealed class DiagnosticsService(AdminDbContext db)
{
    public async Task<DiagnosticsResult> ReadAsync(string? messageId, CancellationToken ct) => new(await db.OutboxMessages.CountAsync(x => x.PublishedAt == null, ct), await db.MessageLogs.CountAsync(x => x.Status == "DeadLettered", ct), await db.MessageLogs.AsNoTracking().Where(x => messageId == null || x.MessageId == messageId).OrderByDescending(x => x.Id).Take(100).ToListAsync(ct), await db.AuditLogs.AsNoTracking().OrderByDescending(x => x.Id).Take(20).ToListAsync(ct));
}
