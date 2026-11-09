using System.Security.Claims;
using GenPower.Client.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Controllers;

public abstract class OperationController : Controller
{
    protected string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    protected async Task<bool> ExecuteAsync(Func<Task> operation)
    {
        try
        {
            await operation();
            return true;
        }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", ex.Message); }
        catch (DbUpdateConcurrencyException) { ModelState.AddModelError("", "This record changed. Reload and try again."); }
        catch (DbUpdateException) { ModelState.AddModelError("", "The operation conflicts with an existing record. Check duplicate assignments, periods or pending requests."); }
        catch (System.Data.Common.DbException) { ModelState.AddModelError("", "The database is temporarily unavailable. Please try again shortly."); }
        catch (HttpRequestException) { ModelState.AddModelError("", "The external service could not be reached. Please try again. No payment has been marked successful."); }
        catch (TaskCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested) { ModelState.AddModelError("", "The service took too long to respond. Check your invoice before retrying a payment."); }
        catch (Stripe.StripeException) { ModelState.AddModelError("", "Stripe could not complete this request. Check the local test configuration or try again shortly. No payment has been marked successful."); }
        return false;
    }
    protected void FlashErrors() => TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
}
