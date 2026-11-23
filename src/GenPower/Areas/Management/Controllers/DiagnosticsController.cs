using GenPower.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin")]
[Area("Management")]
public sealed class DiagnosticsController(DiagnosticsService service) : Controller
{
    public async Task<IActionResult> Index(string? messageId, CancellationToken ct) => View(await service.ReadAsync(messageId, ct));
}
