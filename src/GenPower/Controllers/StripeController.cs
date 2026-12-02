using GenPower.Client.Integrations;
using GenPower.Admin.Fuel;
using GenPower.Client.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

public sealed class StripeController(IPaymentGateway gateway, CardCheckoutService service, FuelCheckoutService fuelCheckout, ILogger<StripeController> logger) : Controller
{
    [AllowAnonymous, IgnoreAntiforgeryToken, HttpPost("/stripe/webhook"), RequestSizeLimit(262144)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        try
        {
            using var reader = new StreamReader(Request.Body);
            var body = await reader.ReadToEndAsync(ct);
            var notification = gateway.VerifyWebhook(body, Request.Headers["Stripe-Signature"].ToString());
            if (notification is not null)
            {
                if (await fuelCheckout.HasAttemptAsync(notification.Reference, ct))
                    await fuelCheckout.RefreshAsync(notification.Reference, notification.SessionId, ct);
                else
                    await service.RefreshAsync(notification.Reference, notification.SessionId, null, ct);
            }
            return Ok();
        }
        catch (Stripe.StripeException) { return BadRequest("Invalid Stripe webhook."); }
        catch (BusinessRuleException) { return BadRequest("Webhook details could not be verified."); }
        catch (GenPower.Admin.Services.BusinessRuleException) { return BadRequest("Webhook details could not be verified."); }
        catch (Newtonsoft.Json.JsonException) { return BadRequest("Invalid webhook body."); }
        catch (System.Text.Json.JsonException) { return BadRequest("Invalid webhook body."); }
        catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Stripe webhook processing failed; delivery can be retried."); return StatusCode(503, "Payment confirmation is temporarily unavailable. Retry delivery."); }
    }
}
