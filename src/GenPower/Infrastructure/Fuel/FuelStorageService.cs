using GenPower.Admin.Data;
using GenPower.Admin.Models;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Admin.Fuel;

public sealed class FuelStorageService(FuelDbContext db, AdminDbContext adminDb, ManagerScope scope, UserManager<ApplicationUser> users)
{
    public IQueryable<FuelWarehouse> Warehouses =>
        db.Warehouses.AsNoTracking().Where(w => scope.IsAdmin || w.OwnerId == scope.ManagerId);

    public IQueryable<Generator> Generators(string owner) =>
        adminDb.Generators.AsNoTracking().Where(g => g.ManagerId == owner && g.IsActive);

    public async Task<IReadOnlyList<FuelTransferDestination>> RefuellableGeneratorsAsync(string owner, CancellationToken ct)
    {
        var generators = await Generators(owner).Where(g => g.FuelLitres != null && g.TankLitres != null)
            .OrderBy(g => g.Name).ToListAsync(ct);
        var now = DateTime.UtcNow;
        return generators.Select(g => new FuelTransferDestination(g.Id, g.Name, g.RefillLitresAt(now) ?? 0))
            .Where(g => g.FreeLitres > 0).ToArray();
    }

    public async Task<decimal?> TransferLimitAsync(string warehouseId, string generatorId, int? tankPosition, CancellationToken ct)
    {
        var warehouse = await Warehouses.Include(w => w.Tanks).SingleOrDefaultAsync(w => w.Id == warehouseId, ct);
        if (warehouse is null)
            return null;
        var generator = await Generators(warehouse.OwnerId).SingleOrDefaultAsync(g => g.Id == generatorId, ct);
        if (generator is null)
            return null;

        var stock = warehouse.Tanks.Where(t => tankPosition == null || t.Position == tankPosition).Sum(t => t.StoredLitres);
        return Math.Min(2_000_000m, Math.Min(stock, generator.RefillLitresAt(DateTime.UtcNow) ?? 0));
    }

    private IQueryable<FuelOrder> OpenOrders => db.Orders.Where(o =>
        o.WarehouseId != null && o.Status != "Delivered" && o.Status != "Rejected" && o.Status != "Cancelled");

    public async Task<IReadOnlyList<FuelWarehouseQuote>> QuotesAsync(CancellationToken ct)
    {
        var warehouses = await Warehouses.Include(w => w.Tanks).OrderBy(w => w.Name).ToListAsync(ct);
        var reservations = await OpenOrders.Where(o => Warehouses.Any(w => w.Id == o.WarehouseId))
            .GroupBy(o => o.WarehouseId!).Select(group => new
            {
                Id = group.Key,
                Litres = group.Sum(o => (o.ApprovedLitres > 0 ? o.ApprovedLitres : o.RequestedLitres) - o.DeliveredLitres)
            }).ToDictionaryAsync(r => r.Id, r => r.Litres, ct);
        var owners = await OwnerNamesAsync(warehouses, ct);
        return warehouses.Select(w => new FuelWarehouseQuote(w,
            Math.Max(0, w.FreeLitres - reservations.GetValueOrDefault(w.Id)), owners.GetValueOrDefault(w.OwnerId, ""))).ToArray();
    }

    public Task<Dictionary<string, string>> OwnerNamesAsync(IEnumerable<FuelWarehouse> warehouses, CancellationToken ct)
    {
        var ids = warehouses.Select(w => w.OwnerId).Distinct().ToArray();
        return adminDb.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.BusinessName ?? u.DisplayName ?? u.UserName ?? "", ct);
    }

    public Task<decimal> ReservedLitresAsync(string warehouseId, CancellationToken ct) =>
        OpenOrders.Where(o => o.WarehouseId == warehouseId)
            .SumAsync(o => (o.ApprovedLitres > 0 ? o.ApprovedLitres : o.RequestedLitres) - o.DeliveredLitres, ct);

    public async Task<string> SaveWarehouseAsync(FuelWarehouseForm form, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(form.Name) || form.Name.Length > 100 ||
            string.IsNullOrWhiteSpace(form.Address) || form.Address.Length > 480 ||
            !Geography.ValidPoint(form.Latitude, form.Longitude))
            throw new BusinessRuleException("Enter a warehouse name, address and delivery pin.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var name = form.Name.Trim();
        var address = form.Address.Trim();
        var latitude = Geography.Normalize(form.Latitude!.Value);
        var longitude = Geography.Normalize(form.Longitude!.Value);
        FuelWarehouse warehouse;
        if (form.Id is null)
        {
            var owner = scope.IsAdmin ? form.OwnerId : scope.ManagerId;
            if (string.IsNullOrWhiteSpace(owner))
                throw new BusinessRuleException("Choose the warehouse's generator owner.");
            var manager = await users.FindByIdAsync(owner);
            if (manager is null || !await users.IsInRoleAsync(manager, "Manager"))
                throw new BusinessRuleException("Choose a valid generator owner.");
            warehouse = new FuelWarehouse { OwnerId = owner };
            db.Warehouses.Add(warehouse);
        }
        else
        {
            warehouse = await LockOwnedAsync(form.Id, ct);
            if (warehouse.Version != form.Version)
                throw new BusinessRuleException("The warehouse changed. Reload and try again.");
            if ((warehouse.Address != address || !Geography.SamePoint(warehouse.Latitude, warehouse.Longitude, latitude, longitude)) &&
                await OpenOrders.AnyAsync(o => o.WarehouseId == warehouse.Id, ct))
                throw new BusinessRuleException("Finish this warehouse's open deliveries before changing its delivery location.");
            warehouse.Version++;
        }
        if (await db.Warehouses.AnyAsync(w => w.OwnerId == warehouse.OwnerId && w.Name == name && w.Id != warehouse.Id, ct))
            throw new BusinessRuleException("You already have a warehouse with this name.");
        warehouse.Name = name;
        warehouse.Address = address;
        warehouse.Latitude = latitude;
        warehouse.Longitude = longitude;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return warehouse.Id;
    }

    internal async Task<FuelWarehouse> LockOwnedAsync(string id, CancellationToken ct)
    {
        var warehouse = await LockAsync(id, ct);
        if (warehouse is null || (!scope.IsAdmin && warehouse.OwnerId != scope.ManagerId))
            throw new BusinessRuleException("Warehouse not found for your account.");
        return warehouse;
    }

    private async Task<FuelWarehouse?> LockAsync(string id, CancellationToken ct) =>
        (await db.Warehouses.FromSqlInterpolated($"SELECT * FROM fuel_warehouses WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    internal Task<List<FuelStorageTank>> LockTanksAsync(string id, CancellationToken ct) =>
        db.StorageTanks.FromSqlInterpolated($"SELECT * FROM fuel_storage_tanks WHERE WarehouseId={id} AND RemovedAt IS NULL ORDER BY fuel_storage_tanks.Position FOR UPDATE")
            .IgnoreQueryFilters().ToListAsync(ct);

    public async Task SaveTankAsync(FuelTankForm form, string actor, CancellationToken ct)
    {
        if (form.CapacityLitres is not decimal capacity)
            throw new BusinessRuleException("Enter the tank's capacity.");
        ValidateLitres(capacity);
        if (form.StoredLitres < 0 || form.StoredLitres > capacity ||
            decimal.Round(form.StoredLitres, 3) != form.StoredLitres)
            throw new BusinessRuleException("Enter a fuel level within the tank's capacity with up to three decimal places.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var warehouse = await LockOwnedAsync(form.WarehouseId, ct);
        if (form.Id is null)
        {
            var lastPosition = await db.StorageTanks.IgnoreQueryFilters().Where(t => t.WarehouseId == warehouse.Id)
                .MaxAsync(t => (int?)t.Position, ct) ?? 0;
            var newTank = new FuelStorageTank
            {
                WarehouseId = warehouse.Id, Position = lastPosition + 1, CapacityLitres = capacity, StoredLitres = form.StoredLitres
            };
            db.StorageTanks.Add(newTank);
            if (newTank.StoredLitres > 0)
                Record(warehouse.Id, newTank.Position, "Opening stock", newTank.StoredLitres, actor: actor);
            if (warehouse.UnallocatedLitres > 0)
                warehouse.UnallocatedLitres = Fill(warehouse.Id, [newTank], warehouse.UnallocatedLitres, "Moved into tank", actor: actor);
        }
        else
        {
            var tanks = await LockTanksAsync(warehouse.Id, ct);
            var tank = RequireTank(tanks, form.Id, form.Version);
            var spaceChange = capacity - form.StoredLitres - (tank.CapacityLitres - tank.StoredLitres);
            if (spaceChange < 0)
                await CheckSpaceAsync(warehouse, tanks.Sum(t => t.CapacityLitres - t.StoredLitres) + spaceChange, ct);

            var adjustment = form.StoredLitres - tank.StoredLitres;
            tank.CapacityLitres = capacity;
            tank.StoredLitres = form.StoredLitres;
            if (adjustment != 0)
                Record(warehouse.Id, tank.Position, adjustment > 0 ? "Stock correction added" : "Stock correction deducted",
                    Math.Abs(adjustment), actor: actor);
            if (spaceChange > 0 && warehouse.UnallocatedLitres > 0)
                warehouse.UnallocatedLitres = Fill(warehouse.Id, tanks, warehouse.UnallocatedLitres, "Moved into tank", actor: actor);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RemoveTankAsync(string warehouseId, string id, long version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var warehouse = await LockOwnedAsync(warehouseId, ct);
        var tanks = await LockTanksAsync(warehouse.Id, ct);
        var tank = RequireTank(tanks, id, version);
        if (tank.StoredLitres > 0)
            throw new BusinessRuleException("Empty the tank before removing it.");
        await CheckSpaceAsync(warehouse, tanks.Sum(t => t.CapacityLitres - t.StoredLitres) - tank.CapacityLitres, ct);
        tank.RemovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static FuelStorageTank RequireTank(IEnumerable<FuelStorageTank> tanks, string id, long version)
    {
        var tank = tanks.SingleOrDefault(t => t.Id == id) ?? throw new BusinessRuleException("Tank not found in this warehouse.");
        if (tank.Version != version)
            throw new BusinessRuleException("This tank changed. Reopen it to review the latest fuel level.");
        return tank;
    }

    private async Task CheckSpaceAsync(FuelWarehouse warehouse, decimal freeSpace, CancellationToken ct)
    {
        var reserved = await ReservedLitresAsync(warehouse.Id, ct);
        if (reserved > Math.Max(0, freeSpace - warehouse.UnallocatedLitres))
            throw new BusinessRuleException($"Keep at least {reserved:#,##0.###} L of storage space for open deliveries.");
    }

    internal async Task<decimal> StoreDeliveryAsync(FuelOrder order, decimal litres, CancellationToken ct)
    {
        if (order.WarehouseId is null || litres == 0)
            return 0;
        var warehouse = await LockAsync(order.WarehouseId, ct);
        if (warehouse is null || warehouse.OwnerId != order.OwnerId)
            throw new PermanentMessageException("Delivery does not match the owner's warehouse.");
        var tanks = await LockTanksAsync(warehouse.Id, ct);
        var remainder = Fill(warehouse.Id, tanks, litres, "Delivery", order.Id);
        if (remainder > 0)
        {
            warehouse.UnallocatedLitres += remainder;
            Record(warehouse.Id, null, "Unallocated delivery", remainder, order.Id);
        }
        return remainder;
    }

    private decimal Fill(string warehouseId, IEnumerable<FuelStorageTank> tanks, decimal litres, string kind,
        string? orderId = null, string? actor = null)
    {
        foreach (var tank in tanks)
        {
            if (litres == 0) break;
            var portion = Math.Min(litres, tank.CapacityLitres - tank.StoredLitres);
            if (portion == 0) continue;
            tank.StoredLitres += portion;
            litres -= portion;
            Record(warehouseId, tank.Position, kind, portion, orderId, actor: actor);
        }
        return litres;
    }

    public async Task TransferAsync(FuelTransferForm form, string actor, CancellationToken ct)
    {
        ValidateLitres(form.Litres);
        if (!Guid.TryParseExact(form.TransferId, "D", out _))
            throw new BusinessRuleException("Reload the warehouse before recording the transfer.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var warehouse = await LockOwnedAsync(form.WarehouseId, ct);
        if (await db.StockMovements.AnyAsync(m => m.WarehouseId == warehouse.Id && m.TransferId == form.TransferId, ct))
            return;
        var generator = await Generators(warehouse.OwnerId).SingleOrDefaultAsync(g => g.Id == form.GeneratorId, ct);
        if (generator is null)
            throw new BusinessRuleException("Choose an active generator owned by this warehouse's owner.");
        var tanks = await LockTanksAsync(warehouse.Id, ct);
        var sources = form.TankPosition is int position ? tanks.Where(t => t.Position == position).ToArray() : tanks.ToArray();
        if (sources.Sum(t => t.StoredLitres) < form.Litres)
            throw new BusinessRuleException("There is not enough fuel in the selected storage.");

        var now = DateTime.UtcNow;
        if (generator.RefillLitresAt(now) is not decimal free || free < form.Litres
            || generator.EstimatedFuelAt(now) is not decimal estimatedFuel)
            throw new BusinessRuleException("This generator has insufficient estimated tank space. Check its fuel level or enter a smaller transfer.");

        var newLevel = decimal.Round(estimatedFuel + form.Litres, 6);
        var recordedFuel = decimal.Round(newLevel, 3);
        var trackingSince = generator.BurnLitresPerHour > 0 ? now : (DateTime?)null;
        var updatedEstimate = trackingSince.HasValue || generator.RuntimeFuelLitres.HasValue ? newLevel : (decimal?)null;

        // Shares the same database transaction as the tank deductions and uses the generator's optimistic version.
        var updated = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE generators SET FuelLitres = {recordedFuel}, RuntimeFuelLitres = {updatedEstimate},
                FuelTrackingSinceUtc = {trackingSince}, Version = Version + 1
            WHERE Id = {generator.Id} AND ManagerId = {warehouse.OwnerId} AND Version = {generator.Version}
              AND IsActive = 1 AND {newLevel} <= TankLitres
            """, ct);
        if (updated != 1)
            throw new BusinessRuleException("The generator fuel level changed. Review it before transferring.");

        var remaining = form.Litres;
        foreach (var tank in sources)
        {
            if (remaining == 0) break;
            var portion = Math.Min(remaining, tank.StoredLitres);
            if (portion == 0) continue;
            tank.StoredLitres -= portion;
            remaining -= portion;
            Record(warehouse.Id, tank.Position, "Transfer to generator", portion,
                generator: generator.Name, actor: actor, transferId: form.TransferId);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static void ValidateLitres(decimal litres)
    {
        if (litres <= 0 || litres > 2_000_000 || decimal.Round(litres, 3) != litres)
            throw new BusinessRuleException("Enter a quantity from 0.001 to 2,000,000 litres with up to three decimal places.");
    }

    private void Record(string warehouseId, int? tankPosition, string kind, decimal litres,
        string? orderId = null, string? generator = null, string? actor = null, string? transferId = null) =>
        db.StockMovements.Add(new FuelStockMovement
        {
            WarehouseId = warehouseId, TankPosition = tankPosition, OrderId = orderId, Kind = kind,
            Litres = litres, GeneratorName = generator, ActorId = actor, TransferId = transferId
        });
}
