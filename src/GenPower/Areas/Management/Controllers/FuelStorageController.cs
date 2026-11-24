using GenPower.Admin.Data;
using GenPower.Admin.Fuel;
using GenPower.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Admin.Controllers;

[Area("Management"), Authorize(Roles = "Admin,Manager")]
public sealed class FuelStorageController(FuelDbContext db, AdminDbContext adminDb, FuelStorageService storage,
    UserManager<ApplicationUser> users) : OperationController
{
    public async Task<IActionResult> Index(string? generatorId, CancellationToken ct)
    {
        var query = storage.Warehouses;
        if (generatorId is not null)
        {
            var generator = await adminDb.Generators.AsNoTracking().SingleOrDefaultAsync(g => g.Id == generatorId && g.IsActive, ct);
            if (generator?.ManagerId is not string owner)
                return NotFound();
            query = query.Where(w => w.OwnerId == owner);
            ViewBag.GeneratorId = generator.Id;
            ViewBag.GeneratorName = generator.Name;
        }
        var warehouses = await query.Include(w => w.Tanks).OrderBy(w => w.Name).ToListAsync(ct);
        return View(new FuelWarehouseList(warehouses, await storage.OwnerNamesAsync(warehouses, ct)));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string? id, CancellationToken ct)
    {
        if (id is null)
        {
            await OwnersAsync();
            return View(new FuelWarehouseForm());
        }
        var warehouse = await storage.Warehouses.SingleOrDefaultAsync(w => w.Id == id, ct);
        if (warehouse is null)
            return NotFound();
        return View(new FuelWarehouseForm
        {
            Id = warehouse.Id, Name = warehouse.Name, Address = warehouse.Address, Latitude = warehouse.Latitude,
            Longitude = warehouse.Longitude, Version = warehouse.Version
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(FuelWarehouseForm form, CancellationToken ct)
    {
        string? id = null;
        if (ModelState.IsValid && await ExecuteAsync(async () => id = await storage.SaveWarehouseAsync(form, ct)))
        {
            TempData["Success"] = "Warehouse saved.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (form.Id is null)
            await OwnersAsync();
        return View(form);
    }

    public Task<IActionResult> Details(string id, string? generatorId, CancellationToken ct) =>
        WarehouseViewAsync(id, new FuelTransferForm { WarehouseId = id, GeneratorId = generatorId ?? "" }, ct);

    [HttpGet]
    public async Task<IActionResult> EditTank(string warehouseId, string? id, string? generatorId, CancellationToken ct)
    {
        var page = await TankPageAsync(warehouseId, id, generatorId, null, ct);
        return page is null ? NotFound() : View(page);
    }

    [HttpPost]
    public async Task<IActionResult> EditTank([Bind(Prefix = nameof(FuelTankPage.Form))] FuelTankForm form,
        string? generatorId, CancellationToken ct)
    {
        if (ModelState.IsValid && await ExecuteAsync(() => storage.SaveTankAsync(form, ActorId, ct)))
        {
            TempData["Success"] = form.Id is null ? "Tank added." : "Tank saved.";
            return RedirectToAction(nameof(Details), new { id = form.WarehouseId, generatorId });
        }
        var page = await TankPageAsync(form.WarehouseId, form.Id, generatorId, form, ct);
        return page is null ? NotFound() : View(page);
    }

    [HttpGet]
    public async Task<IActionResult> RemoveTank(string warehouseId, string id, string? generatorId, CancellationToken ct)
    {
        var page = await TankPageAsync(warehouseId, id, generatorId, null, ct);
        return page?.Tank is null ? NotFound() : View(page);
    }

    [HttpPost, ActionName(nameof(RemoveTank))]
    public async Task<IActionResult> ConfirmRemoval(string warehouseId, string id, long version, string? generatorId, CancellationToken ct)
    {
        if (ModelState.IsValid && await ExecuteAsync(() => storage.RemoveTankAsync(warehouseId, id, version, ct)))
        {
            TempData["Success"] = "Tank removed.";
            return RedirectToAction(nameof(Details), new { id = warehouseId, generatorId });
        }
        var page = await TankPageAsync(warehouseId, id, generatorId, null, ct);
        return page?.Tank is null ? NotFound() : View(nameof(RemoveTank), page);
    }

    private async Task<FuelTankPage?> TankPageAsync(string warehouseId, string? id, string? generatorId, FuelTankForm? form, CancellationToken ct)
    {
        var warehouse = await storage.Warehouses.SingleOrDefaultAsync(w => w.Id == warehouseId, ct);
        if (warehouse is null)
            return null;
        var tank = id is null ? null : await db.StorageTanks.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == id && t.WarehouseId == warehouse.Id, ct);
        if (id is not null && tank is null)
            return null;
        return new(warehouse, tank, form ?? new FuelTankForm
        {
            WarehouseId = warehouse.Id, Id = tank?.Id, Version = tank?.Version ?? 0,
            CapacityLitres = tank?.CapacityLitres, StoredLitres = tank?.StoredLitres ?? 0
        }, generatorId);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> TransferLimit(string id, string generatorId, int? tankPosition, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest();
        var limit = await storage.TransferLimitAsync(id, generatorId, tankPosition, ct);
        return limit is decimal litres ? Json(new { litres }) : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> Transfer([Bind(Prefix = nameof(FuelWarehouseDetails.TransferForm))] FuelTransferForm form, CancellationToken ct)
    {
        if (ModelState.IsValid && await ExecuteAsync(() => storage.TransferAsync(form, ActorId, ct)))
        {
            TempData["Success"] = "Fuel transferred to the generator.";
            return RedirectToAction(nameof(Details), new { id = form.WarehouseId });
        }
        return await WarehouseViewAsync(form.WarehouseId, form, ct);
    }

    private async Task<IActionResult> WarehouseViewAsync(string id, FuelTransferForm transferForm, CancellationToken ct)
    {
        var warehouse = await storage.Warehouses.Include(w => w.Tanks).SingleOrDefaultAsync(w => w.Id == id, ct);
        if (warehouse is null)
            return NotFound();
        var reserved = await storage.ReservedLitresAsync(id, ct);
        var movements = await db.StockMovements.AsNoTracking().Where(m => m.WarehouseId == id)
            .OrderByDescending(m => m.CreatedAt).Take(50).ToListAsync(ct);
        var generators = await storage.RefuellableGeneratorsAsync(warehouse.OwnerId, ct);
        ViewData["Live"] = true;
        return View(nameof(Details), new FuelWarehouseDetails(warehouse, reserved, movements, generators, transferForm));
    }

    private async Task OwnersAsync() =>
        ViewBag.Owners = User.IsInRole("Admin") ? await users.GetUsersInRoleAsync("Manager") : [];
}
