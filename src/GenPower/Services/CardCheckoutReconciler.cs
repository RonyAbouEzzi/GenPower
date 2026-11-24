using GenPower.Client.Data;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Services;

// A closed browser or delayed webhook must not lose a successful card payment.
public sealed class CardCheckoutReconciler(IServiceScopeFactory scopes, ILogger<CardCheckoutReconciler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                List<string> pending;
                using (var scope = scopes.CreateScope())
                {
                    if (!scope.ServiceProvider.GetRequiredService<CardCheckoutService>().Configured)
                        continue;
                    var db = scope.ServiceProvider.GetRequiredService<ClientDbContext>();
                    var cutoff = CardCheckoutService.RecoveryCutoff(DateTime.UtcNow);
                    pending = await db.CardCheckouts.AsNoTracking().Where(c => c.ActiveInvoiceId != null &&
                            (c.Status == "Ready" || c.Status == "Creating" && c.CreatedAt <= cutoff))
                        .OrderBy(c => c.CreatedAt).Select(c => c.Id).ToListAsync(stoppingToken);
                }
                foreach (var checkout in pending)
                {
                    using var scope = scopes.CreateScope();
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(20));
                    try
                    {
                        await scope.ServiceProvider.GetRequiredService<CardCheckoutService>().ReconcileAsync(checkout, timeout.Token);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning("Card payment confirmation will be retried for checkout {CheckoutId}; error type {ErrorType}", checkout, ex.GetType().Name);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning("Card payment reconciliation will retry; error type {ErrorType}", ex.GetType().Name); }
        }
    }
}
