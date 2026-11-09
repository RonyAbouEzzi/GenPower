using GenPower.Client.Data;
using GenPower.Messaging.Transport;
using Microsoft.Extensions.Diagnostics.HealthChecks;
namespace GenPower.Client.Infrastructure;

public sealed class DependencyHealthCheck(ClientDbContext db, RabbitConnection rabbit) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (!await db.Database.CanConnectAsync(ct))
            return HealthCheckResult.Unhealthy("Local database unavailable.");
        return rabbit.IsConnected ? HealthCheckResult.Healthy("Database and broker connected.") : HealthCheckResult.Degraded("Broker unavailable; outgoing messages remain in Outbox.");
    }
}
