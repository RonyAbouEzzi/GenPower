using DieselManagement.Application.Abstractions;

namespace DieselManagement.Web.Controllers;

public sealed class StripeController(IStripeCheckoutGateway gateway, StripeCheckoutService checkout,
    ILogger<StripeController> logger) : Controller
{
    [AllowAnonymous, IgnoreAntiforgeryToken, HttpPost("/stripe/webhook"), RequestSizeLimit(262144)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        if (!gateway.WebhooksConfigured)
            return StatusCode(503);
        StripeCheckoutEvent? notification;
        try
        {
            using var reader = new StreamReader(Request.Body);
            notification = gateway.VerifyWebhook(await reader.ReadToEndAsync(ct), Request.Headers["Stripe-Signature"].ToString());
        }
        catch (Exception error) when (error is Stripe.StripeException or RuleException or Newtonsoft.Json.JsonException
            or System.Text.Json.JsonException or FormatException or ArgumentException)
        {
            return BadRequest("Invalid Stripe test webhook.");
        }
        if (notification is null)
            return Ok();
        try
        {
            await checkout.RefreshAsync(notification.AttemptId, notification.SessionId, null, null, ct);
            return Ok();
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Stripe webhook confirmation failed. Delivery can be retried. Error type {ErrorType}.", error.GetType().Name);
            return StatusCode(503);
        }
    }
}
