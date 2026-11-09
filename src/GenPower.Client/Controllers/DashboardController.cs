using GenPower.Client.Repositories;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class DashboardController(IClientRepository repo) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(new ResidentDashboard(
        await repo.ProfileAsync(ActorId, ct), await repo.SubscriptionAsync(ActorId, ct),
        await repo.InvoicesAsync(ActorId, ct), await repo.RequestsAsync(ActorId, ct), await repo.ReadingsAsync(ActorId, ct)));
}
