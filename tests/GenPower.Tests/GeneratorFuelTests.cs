using System.Security.Claims;
using GenPower.Admin.Data;
using GenPower.Admin.Fuel;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Tests;

public sealed class GeneratorFuelTests
{
    private static readonly DateTime StartedAt = new(2026, 11, 23, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Generator_without_a_runtime_baseline_uses_recorded_fuel()
    {
        var generator = new Generator { TankLitres = 300, FuelLitres = 270, BurnLitresPerHour = 22.5m };

        Assert.Equal(12m, generator.EstimatedRunHoursAt(StartedAt.AddDays(1)));
        Assert.Equal(30m, generator.RefillLitresAt(StartedAt.AddDays(1)));
    }

    [Fact]
    public void Running_estimate_counts_elapsed_time_and_stops_at_zero()
    {
        var generator = new Generator { FuelLitres = 270, BurnLitresPerHour = 22.5m, FuelTrackingSinceUtc = StartedAt };

        Assert.Equal(11.5m, generator.EstimatedRunHoursAt(StartedAt.AddMinutes(30)));
        Assert.Equal(0m, generator.EstimatedRunHoursAt(StartedAt.AddHours(13)));
    }

    [Fact]
    public void A_previously_full_tank_has_room_as_fuel_is_used()
    {
        var generator = new Generator
        {
            TankLitres = 289, FuelLitres = 289, BurnLitresPerHour = 22.6m, FuelTrackingSinceUtc = StartedAt
        };

        Assert.Equal(0m, generator.RefillLitresAt(StartedAt));
        Assert.Equal(11.3m, generator.RefillLitresAt(StartedAt.AddMinutes(30)));
        Assert.Equal(0m, generator.EstimatedFuelAt(StartedAt.AddHours(13)));
        Assert.Equal(289m, generator.RefillLitresAt(StartedAt.AddHours(13)));
    }

    [Fact]
    public void Available_space_is_rounded_down_to_the_transfer_precision()
    {
        var generator = new Generator { TankLitres = 289, FuelLitres = 289, RuntimeFuelLitres = 288.9996m };

        Assert.Equal(0m, generator.RefillLitresAt(StartedAt));
    }

    [RequiresReadingDatabases]
    public async Task Refuelling_uses_the_depleted_balance_and_deducts_warehouse_stock_once()
    {
        var connection = Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!;
        var owner = Guid.NewGuid().ToString();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ManagerScope.Claim, owner)], "Test"))
        };
        var scope = new ManagerScope(new HttpContextAccessor { HttpContext = context });
        await using var admin = new AdminDbContext(new DbContextOptionsBuilder<AdminDbContext>().UseMySQL(connection).Options, scope);
        await using var fuel = new FuelDbContext(new DbContextOptionsBuilder<FuelDbContext>().UseMySQL(connection).Options);
        var service = new FuelStorageService(fuel, admin, scope, null!);
        var generator = new Generator
        {
            Id = Guid.NewGuid().ToString(), Name = "Refuelling test generator", Location = "Beirut", ManagerId = owner,
            CapacityAmps = 70, IsActive = true, Version = 1, TankLitres = 289, FuelLitres = 289,
            BurnLitresPerHour = 22.6m, FuelTrackingSinceUtc = DateTime.UtcNow.AddDays(-1)
        };
        var warehouse = new FuelWarehouse { OwnerId = owner, Name = "Refuelling test warehouse" };
        var tank = new FuelStorageTank { WarehouseId = warehouse.Id, Position = 1, CapacityLitres = 500, StoredLitres = 500 };
        var transfer = new FuelTransferForm { WarehouseId = warehouse.Id, GeneratorId = generator.Id, Litres = 290 };

        try
        {
            admin.Generators.Add(generator);
            await admin.SaveChangesAsync();
            warehouse.Tanks.Add(tank);
            fuel.Warehouses.Add(warehouse);
            await fuel.SaveChangesAsync();

            Assert.Equal(289m, Assert.Single(await service.RefuellableGeneratorsAsync(owner, default)).FreeLitres);
            Assert.Equal(289m, await service.TransferLimitAsync(warehouse.Id, generator.Id, null, default));
            await fuel.StorageTanks.Where(t => t.Id == tank.Id).ExecuteUpdateAsync(set => set.SetProperty(t => t.StoredLitres, 200m));
            Assert.Equal(200m, await service.TransferLimitAsync(warehouse.Id, generator.Id, tank.Position, default));
            Assert.Equal(0m, await service.TransferLimitAsync(warehouse.Id, generator.Id, 99, default));
            await fuel.StorageTanks.Where(t => t.Id == tank.Id).ExecuteUpdateAsync(set => set.SetProperty(t => t.StoredLitres, 500m));
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.TransferAsync(transfer, owner, default));
            Assert.Equal(500m, (await fuel.StorageTanks.AsNoTracking().SingleAsync(t => t.Id == tank.Id)).StoredLitres);

            transfer.Litres = 289;
            await service.TransferAsync(transfer, owner, default);
            await service.TransferAsync(transfer, owner, default);

            var refuelled = await admin.Generators.AsNoTracking().SingleAsync(g => g.Id == generator.Id);
            Assert.Equal(289m, refuelled.RuntimeFuelLitres);
            Assert.True(refuelled.EstimatedRunHoursAt(DateTime.UtcNow) > 12);
            Assert.Equal(211m, (await fuel.StorageTanks.AsNoTracking().SingleAsync(t => t.Id == tank.Id)).StoredLitres);
            Assert.Equal(1, await fuel.StockMovements.CountAsync(m => m.WarehouseId == warehouse.Id));
        }
        finally
        {
            await fuel.StockMovements.Where(m => m.WarehouseId == warehouse.Id).ExecuteDeleteAsync();
            await fuel.StorageTanks.Where(t => t.Id == tank.Id).ExecuteDeleteAsync();
            await fuel.Warehouses.Where(w => w.Id == warehouse.Id).ExecuteDeleteAsync();
            await admin.Generators.Where(g => g.Id == generator.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public void Inactive_generator_keeps_its_balance_until_reactivated()
    {
        var generator = new Generator { FuelLitres = 270, BurnLitresPerHour = 22.5m, RuntimeFuelLitres = 225 };
        var resumedAt = StartedAt.AddHours(5);

        Assert.Equal(10m, generator.EstimatedRunHoursAt(resumedAt));

        generator.IsActive = true;
        generator.FuelTrackingSinceUtc = resumedAt;
        Assert.Equal(9m, generator.EstimatedRunHoursAt(resumedAt.AddHours(1)));
    }
}
