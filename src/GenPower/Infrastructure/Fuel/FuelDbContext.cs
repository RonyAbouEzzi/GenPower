using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Fuel;
public sealed class FuelDbContext(DbContextOptions<FuelDbContext> options):DbContext(options)
{
    public DbSet<FuelWarehouse> Warehouses => Set<FuelWarehouse>();
    public DbSet<FuelStorageTank> StorageTanks => Set<FuelStorageTank>();
    public DbSet<FuelStockMovement> StockMovements => Set<FuelStockMovement>();
    public DbSet<FuelOrder> Orders=>Set<FuelOrder>();public DbSet<FuelPrice> Prices=>Set<FuelPrice>();public DbSet<FuelInvoice> Invoices=>Set<FuelInvoice>();public DbSet<FuelPayment> Payments=>Set<FuelPayment>();public DbSet<FuelHistory> History=>Set<FuelHistory>();public DbSet<FuelOutbox> Outbox=>Set<FuelOutbox>();public DbSet<FuelInbox> Inbox=>Set<FuelInbox>();public DbSet<FuelLog> Logs=>Set<FuelLog>();
    protected override void OnModelCreating(ModelBuilder m){m.Entity<FuelPrice>().ToTable("fuel_prices");m.Entity<FuelOrder>().ToTable("fuel_orders");m.Entity<FuelInvoice>().ToTable("fuel_invoices");m.Entity<FuelPayment>().ToTable("fuel_payments");m.Entity<FuelHistory>().ToTable("fuel_history");m.Entity<FuelOutbox>().ToTable("fuel_outbox");m.Entity<FuelInbox>().ToTable("fuel_inbox");m.Entity<FuelLog>().ToTable("fuel_message_logs");ConfigureStorage(m);foreach(var entity in m.Model.GetEntityTypes())foreach(var p in entity.GetProperties()){if(p.ClrType==typeof(string))p.SetMaxLength(p.Name=="Id"||p.Name.EndsWith("Id")?36:255);if(p.ClrType==typeof(decimal)){p.SetPrecision(14);p.SetScale(p.Name=="Price"?4:p.Name.Contains("Litres")||p.Name=="Quantity"?3:2);}if(p.ClrType==typeof(DateTime)||p.ClrType==typeof(DateTime?))p.SetColumnType("datetime(6)");}
        m.Entity<FuelOrder>().Property(o => o.DistanceKm).HasPrecision(14, 3);
        m.Entity<FuelOrder>().Property(o => o.WarehouseName).HasMaxLength(100);
        m.Entity<FuelWarehouse>().Property(w => w.Name).HasMaxLength(100);
        m.Entity<FuelWarehouse>().Property(w => w.Address).HasMaxLength(480);
        m.Entity<FuelPayment>().Property(p => p.Method).HasDefaultValue("Simulation");
        m.Entity<FuelPayment>().Property(p => p.ProviderSessionId).HasMaxLength(255);
        m.Entity<FuelOrder>().Property(o=>o.Address).HasMaxLength(600);m.Entity<FuelOrder>().Property(o=>o.Note).HasMaxLength(500);m.Entity<FuelOrder>().Property(o=>o.Version).IsConcurrencyToken();m.Entity<FuelOrder>().HasIndex(o=>new{o.OwnerId,o.CreatedAt});m.Entity<FuelPrice>().Property(o=>o.Version).IsConcurrencyToken();m.Entity<FuelInvoice>().Ignore(i=>i.Balance);m.Entity<FuelInvoice>().HasOne<FuelOrder>().WithMany().HasForeignKey(i=>i.OrderId).OnDelete(DeleteBehavior.Restrict);m.Entity<FuelInvoice>().HasIndex(i=>i.Number).IsUnique();m.Entity<FuelPayment>().HasOne<FuelInvoice>().WithMany().HasForeignKey(p=>p.InvoiceId).OnDelete(DeleteBehavior.Restrict);m.Entity<FuelPayment>().Property(p=>p.Note).HasMaxLength(500);m.Entity<FuelHistory>().HasOne<FuelOrder>().WithMany().HasForeignKey(h=>h.OrderId).OnDelete(DeleteBehavior.Restrict);m.Entity<FuelHistory>().Property(h=>h.Detail).HasMaxLength(1000);m.Entity<FuelOutbox>().Property(o=>o.Payload).HasColumnType("longtext");m.Entity<FuelOutbox>().Property(o=>o.LastError).HasMaxLength(1000);m.Entity<FuelLog>().Property(o=>o.Detail).HasMaxLength(1000);}
    private static void ConfigureStorage(ModelBuilder model)
    {
        model.Entity<FuelWarehouse>().ToTable("fuel_warehouses", table =>
            table.HasCheckConstraint("CK_fuel_warehouse_unallocated", "UnallocatedLitres >= 0"));
        model.Entity<FuelWarehouse>().HasIndex(w => new { w.OwnerId, w.Name }).IsUnique();
        model.Entity<FuelWarehouse>().Property(w => w.Version).IsConcurrencyToken();
        model.Entity<FuelStorageTank>().ToTable("fuel_storage_tanks", table =>
            table.HasCheckConstraint("CK_fuel_storage_tank_capacity", "CapacityLitres > 0 AND StoredLitres >= 0 AND StoredLitres <= CapacityLitres"));
        model.Entity<FuelStorageTank>().HasIndex(t => new { t.WarehouseId, t.Position }).IsUnique();
        model.Entity<FuelStorageTank>().HasQueryFilter(t => t.RemovedAt == null);
        model.Entity<FuelStorageTank>().Property(t => t.Version).HasDefaultValue(1L).IsConcurrencyToken();
        model.Entity<FuelWarehouse>().HasMany(w => w.Tanks).WithOne().HasForeignKey(t => t.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<FuelStockMovement>().ToTable("fuel_stock_movements", table =>
            table.HasCheckConstraint("CK_fuel_stock_movement_litres", "Litres > 0"));
        model.Entity<FuelStockMovement>().HasIndex(m => new { m.WarehouseId, m.CreatedAt });
        model.Entity<FuelStockMovement>().HasIndex(m => new { m.WarehouseId, m.TransferId });
        model.Entity<FuelStockMovement>().HasOne<FuelWarehouse>().WithMany().HasForeignKey(m => m.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<FuelOrder>().HasOne<FuelWarehouse>().WithMany().HasForeignKey(o => o.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<FuelOrder>().Where(e => e.State == EntityState.Modified))
            entry.Entity.Version = entry.Property(o => o.Version).OriginalValue + 1;
        foreach (var entry in ChangeTracker.Entries<FuelStorageTank>().Where(e => e.State == EntityState.Modified))
            entry.Entity.Version = entry.Property(t => t.Version).OriginalValue + 1;
        return base.SaveChangesAsync(ct);
    }
}
