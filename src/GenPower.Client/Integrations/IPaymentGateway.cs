namespace GenPower.Client.Integrations;

public sealed record GatewayResult(string TransactionId, string Outcome);
public interface IPaymentGateway
{
    Task<GatewayResult> PayAsync(string attemptId, decimal amount, string currency, string testOutcome, CancellationToken ct);
}
/// <summary>Explicit simulation permitted by the assignment. No real card or money is accepted.</summary>
public sealed class DummyPaymentGateway : IPaymentGateway
{
    public Task<GatewayResult> PayAsync(string attemptId, decimal amount, string currency, string testOutcome, CancellationToken ct)
    {
        if (!Guid.TryParse(attemptId, out _) || amount <= 0 || currency.Length != 3 || testOutcome is not ("Succeeded" or "Failed" or "Cancelled"))
            throw new ArgumentException("Invalid simulated payment parameters.");
        return Task.FromResult(new GatewayResult("dummy-" + attemptId, testOutcome));
    }
}
