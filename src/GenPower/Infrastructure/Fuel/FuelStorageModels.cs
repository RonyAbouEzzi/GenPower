using System.ComponentModel.DataAnnotations;

namespace GenPower.Admin.Fuel;

public sealed class FuelWarehouse
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string OwnerId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public decimal UnallocatedLitres { get; set; }
    public long Version { get; set; } = 1;
    public List<FuelStorageTank> Tanks { get; set; } = [];

    public decimal StoredLitres => Tanks.Sum(tank => tank.StoredLitres);
    public decimal CapacityLitres => Tanks.Sum(tank => tank.CapacityLitres);
    public decimal FreeLitres => CapacityLitres - StoredLitres - UnallocatedLitres;
}

public sealed class FuelStorageTank
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string WarehouseId { get; set; } = "";
    public int Position { get; set; }
    public decimal CapacityLitres { get; set; }
    public decimal StoredLitres { get; set; }
    public DateTime? RemovedAt { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FuelStockMovement
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string WarehouseId { get; set; } = "";
    public int? TankPosition { get; set; }
    public string? OrderId { get; set; }
    public string? TransferId { get; set; }
    public string? GeneratorName { get; set; }
    public string? ActorId { get; set; }
    public string Kind { get; set; } = "";
    public decimal Litres { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class FuelWarehouseForm
{
    public string? Id { get; set; }
    public string? OwnerId { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(480)] public string Address { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public long Version { get; set; }
}

public sealed class FuelTankForm
{
    public string? Id { get; set; }
    [Required] public string WarehouseId { get; set; } = "";
    public long Version { get; set; }
    [Required, Range(typeof(decimal), "0.001", "2000000")] public decimal? CapacityLitres { get; set; }
    [Range(typeof(decimal), "0", "2000000")] public decimal StoredLitres { get; set; }
}

public sealed class FuelTransferForm
{
    [Required] public string TransferId { get; set; } = Guid.NewGuid().ToString();
    [Required] public string WarehouseId { get; set; } = "";
    [Required] public string GeneratorId { get; set; } = "";
    public int? TankPosition { get; set; }
    [Range(typeof(decimal), "0.001", "2000000")] public decimal Litres { get; set; }
}

public sealed record FuelWarehouseList(IReadOnlyList<FuelWarehouse> Warehouses, IReadOnlyDictionary<string, string> Owners);
public sealed record FuelTransferDestination(string Id, string Name, decimal FreeLitres);
public sealed record FuelWarehouseDetails(FuelWarehouse Warehouse, decimal ReservedLitres, IReadOnlyList<FuelStockMovement> Movements,
    IReadOnlyList<FuelTransferDestination> Generators, FuelTransferForm TransferForm);
public sealed record FuelTankPage(FuelWarehouse Warehouse, FuelStorageTank? Tank, FuelTankForm Form, string? GeneratorId);
public sealed record FuelWarehouseQuote(FuelWarehouse Warehouse, decimal AvailableLitres, string OwnerName);
