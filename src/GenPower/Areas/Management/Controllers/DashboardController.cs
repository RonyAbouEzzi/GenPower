using GenPower.Admin.Repositories;
using GenPower.Admin.Security;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager,Staff,Collector")]
[Area("Management")]
public sealed class DashboardController(IAdminRepository repo, ManagerScope scope) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (scope.IsCollector) return RedirectToAction("Index", "Collections");
        return View(new AdminDashboard(await repo.GeneratorsAsync(ct), await repo.SubscriptionsAsync(ct),
            await repo.RequestsAsync(ct), await repo.InvoicesAsync(ct), await repo.ReadingsAsync(ct)));
    }
}
