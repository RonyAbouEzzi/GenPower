using GenPower.Client.Services;
using Stripe;
using Stripe.Checkout;
namespace GenPower.Client.Integrations;

public sealed class StripePaymentGateway(IConfiguration config) : IPaymentGateway
{
    public bool Configured => TestKey(config["Stripe:SecretKey"]) && ValidBase(config["Stripe:PublicBaseUrl"]);
    public static bool TestKey(string? key) => key is not null && (key.StartsWith("sk_test_", StringComparison.Ordinal) || key.StartsWith("rk_test_", StringComparison.Ordinal)) && key.Length > 20;
    public static bool ValidBase(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback) && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 && uri.AbsolutePath == "/";
    public static long Cents(decimal amount, string currency)
    {
        if (currency != "USD" || amount < .50m || amount > 999999.99m || decimal.Round(amount, 2) != amount)
            throw new BusinessRuleException("Card checkout supports USD invoices from 0.50 to 999,999.99. Contact the owner for other amounts.");
        return checked((long)(amount * 100));
    }
    private SessionService Service()
    {
        if (!Configured)
            throw new BusinessRuleException("Card payments are not configured yet. Ask Admin to configure the Stripe test secret key and application URL locally.");
        return new SessionService(new StripeClient(new StripeClientOptions { ApiKey = config["Stripe:SecretKey"] }));
    }
    public async Task<CardSession> CreateAsync(CheckoutRequest request, CancellationToken ct)
    {
        var service = Service();
        var amount = Cents(request.Amount, request.Currency);
        var url = config["Stripe:PublicBaseUrl"]!.TrimEnd('/');
        var invoicePath = request.IsFuelInvoice ? "/Management/Fuel" : "/Invoices";
        var session = await service.CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            AllowedPaymentMethodTypes = ["card"],
            ClientReferenceId = request.Id,
            SuccessUrl = url + invoicePath + "/Complete?id=" + request.Id + "&sessionId={CHECKOUT_SESSION_ID}",
            CancelUrl = url + invoicePath + "/CancelCheckout?id=" + request.Id,
            Metadata = new() { { "invoice_id", request.InvoiceId }, { "customer_id", request.CustomerId } },
            LineItems = [new SessionLineItemOptions {Quantity=1,PriceData=new SessionLineItemPriceDataOptions {
                Currency="usd",UnitAmount=amount,ProductData=new SessionLineItemPriceDataProductDataOptions {Name=request.IsFuelInvoice ? "DieselFlow delivery invoice" : "GenPower invoice"}}}]
        }, new RequestOptions { IdempotencyKey = "genpower-card-" + request.Id }, ct);
        return Convert(session);
    }
    public async Task<CardSession> ReadAsync(string sessionId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !sessionId.StartsWith("cs_test_", StringComparison.Ordinal) || sessionId.Length > 255)
            throw new BusinessRuleException("Invalid test checkout reference.");
        return Convert(await Service().GetAsync(sessionId, cancellationToken: ct));
    }
    public async Task<CardSession?> FindAsync(string checkoutId, DateTime createdFrom, DateTime createdThrough, CancellationToken ct)
    {
        var options = new SessionListOptions
        {
            Created = new DateRangeOptions { GreaterThanOrEqual = createdFrom, LessThanOrEqual = createdThrough },
            Limit = 100
        };
        await foreach (var session in Service().ListAutoPagingAsync(options, cancellationToken: ct))
            if (session.ClientReferenceId == checkoutId)
                return Convert(session);
        return null;
    }
    public CardEvent? VerifyWebhook(string body, string signature)
    {
        var secret = config["Stripe:WebhookSecret"];
        if (string.IsNullOrWhiteSpace(secret))
            throw new BusinessRuleException("Stripe webhook signing is not configured.");
        var notification = EventUtility.ConstructEvent(body, signature, secret, tolerance: 300, throwOnApiVersionMismatch: false);
        if (notification.Livemode)
            throw new BusinessRuleException("Only Stripe test events are accepted.");
        if (notification.Type is not ("checkout.session.completed" or "checkout.session.expired"))
            return null;
        if (notification.Data.Object is not Session session || !Guid.TryParse(session.ClientReferenceId, out _))
            throw new BusinessRuleException("Invalid checkout event.");
        return new(notification.Type, session.ClientReferenceId, session.Id);
    }
    private static CardSession Convert(Session s) => new(s.Id, s.ClientReferenceId ?? "", s.Metadata.GetValueOrDefault("invoice_id") ?? "", s.Metadata.GetValueOrDefault("customer_id") ?? "", s.AmountTotal ?? 0, s.Currency ?? "", s.Status ?? "", s.PaymentStatus ?? "", s.PaymentIntentId, s.Url, s.Livemode);
}
