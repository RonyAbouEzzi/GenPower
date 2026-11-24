using GenPower.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin")]
[Area("Management")]
public sealed class DiagnosticsController(DiagnosticsService service) : Controller
{
    public async Task<IActionResult> Index(string? messageId, CancellationToken ct, int failedPage = 1, int logPage = 1, int auditPage = 1)
        => View(await service.ReadAsync(messageId, failedPage, logPage, auditPage, ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retry(string messageId, CancellationToken ct)
    {
        if (!Guid.TryParse(messageId, out _) || await service.RetryAsync(messageId, ct) == 0)
            return NotFound();
        TempData["Success"] = "Message queued for another attempt.";
        return RedirectToAction(nameof(Index), new { messageId });
    }
}
