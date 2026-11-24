using GenPower.Client.Repositories;
using GenPower.Client.Infrastructure;
using GenPower.Client.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class ReadingsController(IClientRepository repo) : OperationController
{
    public async Task<IActionResult> Index(string? q, CancellationToken ct, int page = 1)
    {
        var term = ListSearch.Normalize(q);
        var records = repo.ReadingRecords(ActorId);
        if (term.Length != 0)
            records = records.Where(r => r.Period.Contains(term) || r.MeterNumber.Contains(term));
        ViewData["ListSearch"] = term;
        return View(await PageResult<MeterReadingCopy>.ReadAsync(records.OrderByDescending(r => r.Period)
            .ThenByDescending(r => r.RecordedAt).ThenBy(r => r.Id), page, ct));
    }
}
