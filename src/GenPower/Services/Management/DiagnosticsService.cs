using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Client.Infrastructure;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed record DiagnosticsResult(int Pending, int Failed, PageResult<OutboxMessage> DeadLetters, PageResult<MessageLog> Logs, PageResult<AuditLog> Audits);
public sealed class DiagnosticsService(AdminDbContext db)
{
    public async Task<DiagnosticsResult> ReadAsync(string? messageId, int failedPage, int logPage, int auditPage, CancellationToken ct)
    {
        var deadLetters = db.OutboxMessages.AsNoTracking().Where(x => x.PublishedAt == null && x.DeadLetteredAt != null);
        return new(
            await db.OutboxMessages.CountAsync(x => x.PublishedAt == null && x.DeadLetteredAt == null, ct),
            await deadLetters.CountAsync(ct),
            await PageResult<OutboxMessage>.ReadAsync(deadLetters.Where(x => messageId == null || x.Id == messageId)
                .OrderByDescending(x => x.DeadLetteredAt).ThenBy(x => x.Id), failedPage, ct),
            await PageResult<MessageLog>.ReadAsync(db.MessageLogs.AsNoTracking().Where(x => messageId == null || x.MessageId == messageId)
                .OrderByDescending(x => x.Id), logPage, ct),
            await PageResult<AuditLog>.ReadAsync(db.AuditLogs.AsNoTracking().OrderByDescending(x => x.Id), auditPage, ct));
    }

    public Task<int> RetryAsync(string messageId, CancellationToken ct) => db.OutboxMessages
        .Where(x => x.Id == messageId && x.PublishedAt == null && x.DeadLetteredAt != null)
        .ExecuteUpdateAsync(set => set.SetProperty(x => x.DeadLetteredAt, (DateTime?)null)
            .SetProperty(x => x.NextAttemptAt, (DateTime?)null), ct);
}
