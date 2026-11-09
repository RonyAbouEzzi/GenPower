using GenPower.Client.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class ReadingsController(IClientRepository repo) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await repo.ReadingsAsync(ActorId, ct));
}
