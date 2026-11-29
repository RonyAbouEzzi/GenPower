namespace DieselManagement.Application.Abstractions;

public sealed record StripeCheckoutRequest(string AttemptId, string InvoiceId, decimal Amount)
{
    public static bool Supports(decimal amount) => amount is >= .50m and <= 999999.99m && decimal.Round(amount, 2) == amount;

    public static long UsdCents(decimal amount) => Supports(amount)
        ? (long)(amount * 100)
        : throw new RuleException("Card checkout supports USD balances from $0.50 to $999,999.99.");
}

public sealed record StripeCheckoutSession(string Id, string AttemptId, string InvoiceId, string App,
    long Amount, string Currency, string Mode, string Status, string PaymentStatus,
    string? PaymentIntent, string? Url, bool LiveMode)
{
    public const string Application = "dieselflow";
    public static bool IsTestId(string? id) => id is { Length: > 8 and <= 255 }
        && id.StartsWith("cs_test_", StringComparison.Ordinal) && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}

public sealed record StripeCheckoutEvent(string AttemptId, string SessionId);

public interface IStripeCheckoutGateway
{
    bool Configured { get; }
    bool WebhooksConfigured { get; }
    Task<StripeCheckoutSession> CreateAsync(StripeCheckoutRequest checkout, CancellationToken ct);
    Task<StripeCheckoutSession> ReadAsync(string sessionId, CancellationToken ct);
    Task<StripeCheckoutSession?> FindAsync(string attemptId, DateTime from, DateTime through, CancellationToken ct);
    StripeCheckoutEvent? VerifyWebhook(string body, string signature);
}
