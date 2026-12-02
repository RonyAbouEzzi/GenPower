namespace GenPower.Client.Integrations;

public sealed record CheckoutRequest(string Id, string InvoiceId, string CustomerId, decimal Amount, string Currency, bool IsFuelInvoice = false);
public sealed record CardSession(string Id, string Reference, string InvoiceId, string CustomerId, long Amount, string Currency, string Status, string PaymentStatus, string? PaymentIntent, string? Url, bool LiveMode);
public sealed record CardEvent(string Type, string Reference, string SessionId);
public interface IPaymentGateway
{
    bool Configured
    {
        get;
    }
    Task<CardSession> CreateAsync(CheckoutRequest request, CancellationToken ct);
    Task<CardSession> ReadAsync(string sessionId, CancellationToken ct);
    Task<CardSession?> FindAsync(string checkoutId, DateTime createdFrom, DateTime createdThrough, CancellationToken ct);
    CardEvent? VerifyWebhook(string body, string signature);
}
