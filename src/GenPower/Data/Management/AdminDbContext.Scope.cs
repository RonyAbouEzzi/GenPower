using GenPower.Admin.Models.Entities;
using GenPower.Admin.Security;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Data;

public partial class AdminDbContext
{
    private readonly ManagerScope? _managerScope;
    public bool IsSystemContext => _managerScope?.IsSystem ?? true;
    public void AllowSubscriptionTransfer(string id) => _managerScope?.AllowSubscriptionTransfer(id);
    public bool HasGlobalAccess => _managerScope?.IsGlobal ?? true;
    public string? CurrentManagerId => _managerScope?.ManagerId;
    public bool IsCollector => _managerScope?.IsCollector == true;
    public string? CurrentCollectorId => _managerScope?.CollectorId;
    public DbSet<CollectorArea> CollectorAreas => Set<CollectorArea>();
    public DbSet<CollectorSubscriber> CollectorSubscribers => Set<CollectorSubscriber>();
    public DbSet<CollectorInvoice> CollectorInvoices => Set<CollectorInvoice>();
    public DbSet<CollectorMeterVisit> CollectorMeterVisits => Set<CollectorMeterVisit>();
    private void Owned<T>(ModelBuilder model) where T : class, IManagerOwned
    {
        model.Entity<T>().Property(x => x.ManagerId).HasMaxLength(255);
        model.Entity<T>().HasQueryFilter("Manager", x => HasGlobalAccess || (CurrentManagerId != null && x.ManagerId == CurrentManagerId));
    }
    private void ConfigureScope(ModelBuilder model)
    {
        model.Entity<Area>().Property(x => x.Latitude).HasColumnType("double");
        model.Entity<Area>().Property(x => x.Longitude).HasColumnType("double");
        model.Entity<Customer>().Property(x => x.Latitude).HasColumnType("double");
        model.Entity<Customer>().Property(x => x.Longitude).HasColumnType("double");
        Owned<Area>(model);
        model.Entity<GenPower.Admin.Models.Entities.Plan>().Property(x => x.Maintenance).HasPrecision(12, 2);
        model.Entity<GenPower.Admin.Models.Entities.PlanMonthlyPrice>().Property(x => x.Maintenance).HasPrecision(12, 2);
        model.Entity<GenPower.Admin.Models.Entities.Invoice>().Property(x => x.Maintenance).HasPrecision(12, 2);
        Owned<Generator>(model);
        model.Entity<Generator>().Property(x => x.FuelLatitude).HasColumnType("double");
        model.Entity<Generator>().Property(x => x.FuelLongitude).HasColumnType("double");
        model.Entity<Generator>().Property(x => x.TankLitres).HasPrecision(14, 3);
        model.Entity<Generator>().Property(x => x.FuelLitres).HasPrecision(14, 3);
        model.Entity<Generator>().Property(x => x.BurnLitresPerHour).HasPrecision(14, 3);
        model.Entity<Generator>().Property(x => x.RuntimeFuelLitres).HasPrecision(17, 6);
        model.Entity<Generator>().Property(x => x.FuelTrackingSinceUtc).HasColumnType("datetime(6)");
        Owned<Plan>(model);
        model.Entity<Plan>().Property(x => x.ImageUrl).HasMaxLength(GenPower.Contracts.PlanImageUrls.MaxLength);
        model.Entity<Plan>().Property(x => x.GeneratorId).HasMaxLength(36);
        model.Entity<Plan>().HasOne(x => x.Generator).WithMany().HasForeignKey(x => x.GeneratorId).OnDelete(DeleteBehavior.Restrict);
        Owned<Subscription>(model);
        Owned<PlanChangeRequest>(model);
        Owned<MeterReading>(model);
        Owned<Invoice>(model);
        Owned<PlanMonthlyPrice>(model);
        ConfigureCollectors(model);
        model.Entity<Customer>().Property(x => x.AreaId).HasMaxLength(36);
        model.Entity<Customer>().HasQueryFilter(x => HasGlobalAccess || (CurrentManagerId != null &&
            (IsCollector
                ? CollectorSubscribers.Any(s => s.CollectorId == CurrentCollectorId && s.CustomerId == x.Id) ||
                    CollectorInvoices.Any(i => i.CollectorId == CurrentCollectorId && i.CustomerId == x.Id)
                : Subscriptions.Any(s => s.CustomerId == x.Id && s.ManagerId == CurrentManagerId) ||
                    PlanChangeRequests.Any(r => r.CustomerId == x.Id && r.ManagerId == CurrentManagerId && r.Status == "Pending"))));
        model.Entity<PlanChangeRequest>().Property(x => x.GeneratorId).HasMaxLength(36);
        model.Entity<PlanChangeRequest>().Property(x => x.CustomerName).HasMaxLength(120);
        model.Entity<Invoice>().Property(x => x.CustomerName).HasMaxLength(120);
        model.Entity<MeterReading>().Property(x => x.CustomerName).HasMaxLength(120);
        model.Entity<MeterReading>().Property(x => x.MeterNumber).HasMaxLength(80);
        model.Entity<MeterReading>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<Area>(e => { e.ToTable("areas"); e.HasKey(x => x.Id); e.Property(x => x.Id).HasMaxLength(36); e.Property(x => x.Name).HasMaxLength(100); e.HasIndex(x => new { x.ManagerId, x.Name }).IsUnique().HasDatabaseName("UX_Areas_ManagerName"); });
        model.Entity<GeneratorCoverage>(e => { e.ToTable("generator_coverage"); e.HasKey(x => new { x.GeneratorId, x.AreaId }); e.Property(x => x.GeneratorId).HasMaxLength(36); e.Property(x => x.AreaId).HasMaxLength(36); e.HasOne<Generator>().WithMany().HasForeignKey(x => x.GeneratorId).OnDelete(DeleteBehavior.Cascade); e.HasOne<Area>().WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Restrict); });
    }
    private void ConfigureCollectors(ModelBuilder model)
    {
        model.Entity<CollectorArea>(e =>
        {
            e.ToTable("collector_areas");
            e.HasKey(a => new { a.CollectorId, a.AreaId });
            e.Property(a => a.CollectorId).HasMaxLength(255);
            e.Property(a => a.AreaId).HasMaxLength(36);
        });
        model.Entity<CollectorSubscriber>().HasNoKey().ToView("collector_subscribers");
        model.Entity<CollectorInvoice>().HasNoKey().ToView("collector_invoices");
        model.Entity<CollectorMeterVisit>(e =>
        {
            e.ToTable("collector_meter_visits");
            e.HasKey(v => new { v.SubscriptionId, v.Period, v.ManagerId });
            e.Property(v => v.SubscriptionId).HasMaxLength(36);
            e.Property(v => v.Period).HasMaxLength(7);
            e.Property(v => v.ManagerId).HasMaxLength(255);
            e.Property(v => v.CollectorId).HasMaxLength(255);
            e.Property(v => v.CollectedAt).HasColumnType("datetime(6)");
        });
        model.Entity<Subscription>().HasQueryFilter("CollectorArea", s => !IsCollector ||
            CollectorSubscribers.Any(c => c.CollectorId == CurrentCollectorId && c.SubscriptionId == s.Id) ||
            CollectorInvoices.Any(c => c.CollectorId == CurrentCollectorId && c.SubscriptionId == s.Id));
        model.Entity<MeterReading>().HasQueryFilter("CollectorArea", r => !IsCollector ||
            CollectorSubscribers.Any(c => c.CollectorId == CurrentCollectorId && c.SubscriptionId == r.SubscriptionId));
        model.Entity<Invoice>().HasQueryFilter("CollectorArea", i => !IsCollector ||
            CollectorInvoices.Any(c => c.CollectorId == CurrentCollectorId && c.InvoiceId == i.Id));
        model.Entity<Meter>().HasQueryFilter("CollectorArea", m => !IsCollector ||
            CollectorSubscribers.Any(c => c.CollectorId == CurrentCollectorId && c.SubscriptionId == m.SubscriptionId));
    }
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnforceScope();
        return base.SaveChangesAsync(cancellationToken);
    }
    public override int SaveChanges()
    {
        EnforceScope();
        return base.SaveChanges();
    }
    private void EnforceScope()
    {
        if (HasGlobalAccess)
            return;
        if (CurrentManagerId is null && ChangeTracker.Entries<IManagerOwned>().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            throw new GenPower.Admin.Services.BusinessRuleException("Your account is not assigned to a manager.");
        foreach (var entry in ChangeTracker.Entries<IManagerOwned>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Added && entry.Entity.ManagerId is null)
                entry.Entity.ManagerId = CurrentManagerId;
            var original = entry.State == EntityState.Added ? CurrentManagerId : entry.Property(nameof(IManagerOwned.ManagerId)).OriginalValue as string;
            if (entry.Entity.ManagerId != CurrentManagerId || (original != CurrentManagerId && _managerScope?.IsAllowedTransfer(entry.Entity) != true))
                throw new GenPower.Admin.Services.BusinessRuleException("This record belongs to another manager.");
        }
    }
}
