using DieselManagement.Domain.Entities;
using DieselManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace DieselManagement.Infrastructure.Data;

public sealed class DieselDbContext(DbContextOptions<DieselDbContext> options) : IdentityDbContext<DieselUser>(options)
{
    protected override void OnModelCreating(ModelBuilder m)
    {
        base.OnModelCreating(m);
        m.Entity<DieselUser>().ToTable("asp_net_users"); m.Entity<IdentityRole>().ToTable("asp_net_roles");
        m.Entity<IdentityUserRole<string>>().ToTable("asp_net_user_roles");
        m.Entity<IdentityUserClaim<string>>().ToTable("asp_net_user_claims"); m.Entity<IdentityRoleClaim<string>>().ToTable("asp_net_role_claims");
        m.Entity<IdentityUserLogin<string>>().ToTable("asp_net_user_logins"); m.Entity<IdentityUserToken<string>>().ToTable("asp_net_user_tokens");
        m.Entity<DieselUser>().Property(u=>u.DisplayName).HasMaxLength(100);
        m.Entity<DieselUser>().Property(u=>u.WarehouseId).HasMaxLength(36);
        m.Entity<DieselUser>().Property(x=>x.LockoutEnd).HasConversion(v=>v.HasValue?v.Value.UtcDateTime:(DateTime?)null,v=>v.HasValue?new DateTimeOffset(DateTime.SpecifyKind(v.Value,DateTimeKind.Utc)):(DateTimeOffset?)null);
        Configure<Customer>(m,"customers"); Configure<CustomerAddress>(m,"customer_addresses"); Configure<Warehouse>(m,"warehouses");
        Configure<DieselTank>(m,"diesel_tanks"); Configure<InventoryMovement>(m,"inventory_movements"); Configure<DieselPrice>(m,"diesel_prices");
        Configure<DieselOrder>(m,"diesel_orders"); Configure<DieselOrderItem>(m,"diesel_order_items"); Configure<StockReservation>(m,"stock_reservations");
        Configure<OrderStatusHistory>(m,"order_status_history"); Configure<DeliveryTruck>(m,"delivery_trucks"); Configure<Delivery>(m,"deliveries");
        Configure<Invoice>(m,"invoices"); Configure<Payment>(m,"payments"); Configure<Notification>(m,"notifications"); Configure<AuditLog>(m,"audit_logs");
        Configure<NumberSequence>(m,"number_sequences"); Configure<OutboxMessage>(m,"outbox_messages");
        Configure<ProcessedMessage>(m,"processed_messages"); Configure<MessageLog>(m,"message_logs");
        foreach(var type in m.Model.GetEntityTypes().Where(t=>typeof(Entity).IsAssignableFrom(t.ClrType)))
        foreach(var property in type.GetProperties())
        {
            if(property.ClrType==typeof(string))property.SetMaxLength(property.Name=="Id"?36:255);
            if(property.ClrType==typeof(decimal)||property.ClrType==typeof(decimal?)){property.SetPrecision(14);property.SetScale(property.Name.Contains("Price")||property.Name.Contains("Cost")?4:3);}
            if(property.ClrType==typeof(DateTime)||property.ClrType==typeof(DateTime?))property.SetColumnType("datetime(6)");
        }
        m.Entity<Customer>().Property(c=>c.Source).HasMaxLength(20);
        m.Entity<Customer>().HasIndex(c=>c.UserId).IsUnique(); m.Entity<Customer>().HasIndex(c=>new{c.Source,c.ExternalOwnerId}).IsUnique();
        m.Entity<Customer>().HasOne<DieselUser>().WithMany().HasForeignKey(c=>c.UserId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CustomerAddress>().Property(a=>a.Address).HasMaxLength(600);
        m.Entity<CustomerAddress>().HasOne<Customer>().WithMany().HasForeignKey(a=>a.CustomerId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<DieselTank>().HasOne<Warehouse>().WithMany().HasForeignKey(t=>t.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<DieselUser>().HasOne<Warehouse>().WithMany().HasForeignKey(u=>u.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<DieselTank>().Ignore(t=>t.AvailableLitres);
        m.Entity<DieselTank>().ToTable("diesel_tanks",t=>t.HasCheckConstraint("CK_Tank_Levels","CapacityLitres > 0 AND CurrentLitres >= 0 AND CurrentLitres <= CapacityLitres AND ReservedLitres >= 0 AND ReservedLitres <= CurrentLitres AND MinimumLitres >= 0 AND MinimumLitres <= CapacityLitres"));
        m.Entity<InventoryMovement>().HasOne<DieselTank>().WithMany().HasForeignKey(v=>v.TankId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<InventoryMovement>().Property(v=>v.Reason).HasMaxLength(500); m.Entity<InventoryMovement>().HasIndex(v=>new{v.WarehouseId,v.CreatedAt});
        m.Entity<DieselOrder>().Property(o=>o.DeliveryAddress).HasMaxLength(600);m.Entity<DieselOrder>().Property(o=>o.DecisionReason).HasMaxLength(500);
        m.Entity<DieselOrder>().HasIndex(o=>o.Number).IsUnique();m.Entity<DieselOrder>().HasIndex(o=>new{o.Source,o.ExternalOrderId}).IsUnique();
        m.Entity<DieselOrder>().HasIndex(o=>new{o.CustomerId,o.CreatedAt});m.Entity<DieselOrder>().Ignore(o=>o.RemainingLitres);
        m.Entity<DieselOrder>().HasOne<Customer>().WithMany().HasForeignKey(o=>o.CustomerId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<DieselOrder>().HasOne<DieselTank>().WithMany().HasForeignKey(o=>o.TankId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<DieselOrder>().ToTable("diesel_orders",t=>t.HasCheckConstraint("CK_Order_Amounts","RequestedLitres > 0 AND ApprovedLitres >= 0 AND DeliveredLitres >= 0 AND DeliveredLitres <= ApprovedLitres AND PricePerLitre > 0 AND DeliveryFee >= 0 AND Total >= 0"));
        m.Entity<DieselOrderItem>().HasOne<DieselOrder>().WithMany().HasForeignKey(i=>i.OrderId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<StockReservation>().HasIndex(r=>r.OrderId).IsUnique();
        m.Entity<StockReservation>().HasOne<DieselOrder>().WithMany().HasForeignKey(r=>r.OrderId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<StockReservation>().HasOne<DieselTank>().WithMany().HasForeignKey(r=>r.TankId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<StockReservation>().ToTable("stock_reservations",t=>t.HasCheckConstraint("CK_Reservation_Positive","RemainingLitres >= 0"));
        m.Entity<OrderStatusHistory>().Property(h=>h.Note).HasMaxLength(500);
        m.Entity<OrderStatusHistory>().HasOne<DieselOrder>().WithMany().HasForeignKey(h=>h.OrderId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<DeliveryTruck>().HasIndex(t=>t.PlateNumber).IsUnique();
        m.Entity<DeliveryTruck>().ToTable("delivery_trucks",t=>t.HasCheckConstraint("CK_Truck_Capacity","CapacityLitres > 0 AND CurrentLoadLitres >= 0 AND CurrentLoadLitres <= CapacityLitres"));
        m.Entity<DeliveryTruck>().HasOne<DieselUser>().WithMany().HasForeignKey(t=>t.DefaultDriverId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Delivery>().HasOne<DieselOrder>().WithMany().HasForeignKey(d=>d.OrderId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Delivery>().HasOne<DeliveryTruck>().WithMany().HasForeignKey(d=>d.TruckId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Delivery>().HasOne<DieselUser>().WithMany().HasForeignKey(d=>d.DriverId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Delivery>().HasOne<DieselTank>().WithMany().HasForeignKey(d=>d.TankId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Delivery>().Property(d=>d.Notes).HasMaxLength(500);m.Entity<Delivery>().Ignore(d=>d.AwaitingReturnLitres);
        m.Entity<Delivery>().HasIndex(d=>new{d.DriverId,d.ScheduledAt});m.Entity<Delivery>().HasIndex(d=>new{d.TruckId,d.ScheduledAt});
        m.Entity<Delivery>().ToTable("deliveries",t=>t.HasCheckConstraint("CK_Delivery_Quantities","PlannedLitres > 0 AND LoadedLitres >= 0 AND LoadedLitres <= PlannedLitres AND DeliveredLitres >= 0 AND DeliveredLitres <= LoadedLitres AND ReturnedLitres >= 0 AND ReturnedLitres <= LoadedLitres - DeliveredLitres"));
        m.Entity<Invoice>().HasIndex(i=>i.Number).IsUnique();m.Entity<Invoice>().HasIndex(i=>i.DeliveryId).IsUnique();
        m.Entity<Invoice>().Ignore(i=>i.BalanceDue);m.Entity<Invoice>().Property(i=>i.DeliveryAddress).HasMaxLength(600);
        m.Entity<Invoice>().HasOne<DieselOrder>().WithMany().HasForeignKey(i=>i.OrderId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Invoice>().HasOne<Delivery>().WithMany().HasForeignKey(i=>i.DeliveryId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Invoice>().HasOne<Customer>().WithMany().HasForeignKey(i=>i.CustomerId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Invoice>().ToTable("invoices",t=>t.HasCheckConstraint("CK_Invoice_Amounts","Total >= 0 AND CreditedAmount >= 0 AND CreditedAmount <= Total AND PaidAmount >= 0 AND PaidAmount <= Total - CreditedAmount"));
        m.Entity<Payment>().HasIndex(p=>p.AttemptId).IsUnique();m.Entity<Payment>().Property(p=>p.Note).HasMaxLength(500);
        m.Entity<Payment>().HasOne<Invoice>().WithMany().HasForeignKey(p=>p.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Payment>().ToTable("payments",t=>t.HasCheckConstraint("CK_Payment_Positive","Amount > 0"));
        m.Entity<NumberSequence>().HasIndex(s=>s.Series).IsUnique();
        m.Entity<OutboxMessage>().Property(o=>o.Payload).HasColumnType("longtext");m.Entity<OutboxMessage>().Property(o=>o.LastError).HasMaxLength(1000);
        m.Entity<OutboxMessage>().HasIndex(o=>new{o.PublishedAt,o.CreatedAt});
        m.Entity<AuditLog>().Property(a=>a.Detail).HasMaxLength(1000);m.Entity<MessageLog>().Property(a=>a.Detail).HasMaxLength(1000);
        m.Entity<Notification>().Property(n=>n.Body).HasMaxLength(500);
        foreach(var type in new[]{typeof(Invoice),typeof(Payment),typeof(DieselOrder),typeof(DieselOrderItem)})
        foreach(var prop in m.Model.FindEntityType(type)!.GetProperties().Where(p=>p.ClrType==typeof(decimal)&&!p.Name.Contains("Litres")&&!p.Name.Contains("PerLitre")))prop.SetScale(2);
        m.Entity<DieselPrice>().Property(p => p.PerKilometre).HasPrecision(14, 2);
    }
    private static EntityTypeBuilder<T> Configure<T>(ModelBuilder m,string table) where T:Entity
    { var e=m.Entity<T>();e.ToTable(table);e.HasKey(v=>v.Id);e.Property(v=>v.Version).IsConcurrencyToken();return e; }
    public override Task<int> SaveChangesAsync(CancellationToken ct=default)
    {
        foreach(var e in ChangeTracker.Entries<Entity>().Where(e=>e.State==EntityState.Modified))e.Entity.Version=e.OriginalValues.GetValue<long>(nameof(Entity.Version))+1;
        return base.SaveChangesAsync(ct);
    }
}
