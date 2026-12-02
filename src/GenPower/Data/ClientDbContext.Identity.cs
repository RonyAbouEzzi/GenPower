using GenPower.Client.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Data;

public partial class ClientDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<GenPower.Client.Models.Entities.OutboxMessage>().ToTable("genpower_local_outbox");
        modelBuilder.Entity<GenPower.Client.Models.Entities.ProcessedMessage>().ToTable("genpower_local_processed");
        modelBuilder.Entity<GenPower.Client.Models.Entities.MessageLog>().ToTable("resident_message_logs");
        modelBuilder.Entity<GenPower.Client.Models.Entities.CatalogueState>().ToTable("resident_catalogue_states");
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanChangeRequest>().ToTable("resident_plan_requests");

        modelBuilder.Entity<GenPower.Client.Models.Entities.CardCheckout>(e =>
        {
            e.ToTable("card_checkouts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(36);
            e.Property(x => x.InvoiceId).HasMaxLength(36);
            e.Property(x => x.CustomerId).HasMaxLength(255);
            e.Property(x => x.Amount).HasPrecision(14, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.ActiveInvoiceId).HasMaxLength(36);
            e.HasIndex(x => x.ActiveInvoiceId).IsUnique();
            e.Property(x => x.ProviderSessionId).HasMaxLength(255);
            e.HasIndex(x => x.ProviderSessionId).IsUnique();
            e.Property(x => x.CheckoutUrl).HasMaxLength(2000);
        });
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanCopy>().Property(x => x.Maintenance).HasPrecision(12, 2);
        modelBuilder.Entity<GenPower.Client.Models.Entities.SubscriptionCopy>().Property(x => x.Maintenance).HasPrecision(12, 2);
        modelBuilder.Entity<GenPower.Client.Models.Entities.InvoiceCopy>().Property(x => x.Maintenance).HasPrecision(12, 2);
        modelBuilder.Entity<GenPower.Client.Models.Entities.CustomerProfile>().Property(x => x.Latitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.CustomerProfile>().Property(x => x.Longitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.AreaCopy>().Property(x => x.Latitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.AreaCopy>().Property(x => x.Longitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.CustomerProfile>().Property(x => x.AreaId).HasMaxLength(36);
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanCopy>().Property(x => x.ManagerId).HasMaxLength(255);
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanCopy>().Property(x => x.GeneratorId).HasMaxLength(36);
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanCopy>().Property(x => x.ImageUrl).HasMaxLength(GenPower.Contracts.PlanImageUrls.MaxLength);
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanChangeRequest>().Property(x => x.GeneratorId).HasMaxLength(36);
        modelBuilder.Entity<GenPower.Client.Models.Entities.AreaCopy>(e => { e.ToTable("area_copies"); e.HasKey(x => x.Id); e.Property(x => x.Id).HasMaxLength(36); e.Property(x => x.Name).HasMaxLength(100); });
        modelBuilder.Entity<GenPower.Client.Models.Entities.GeneratorCopy>(e => { e.ToTable("generator_copies"); e.HasKey(x => x.Id); e.Property(x => x.Id).HasMaxLength(36); e.Property(x => x.Name).HasMaxLength(100); e.Property(x => x.Location).HasMaxLength(200); e.Property(x => x.ManagerId).HasMaxLength(255); e.Property(x => x.ManagerName).HasMaxLength(100); });
        modelBuilder.Entity<GenPower.Client.Models.Entities.GeneratorAreaCopy>(e => { e.ToTable("generator_area_copies"); e.HasKey(x => new { x.GeneratorId, x.AreaId }); e.Property(x => x.GeneratorId).HasMaxLength(36); e.Property(x => x.AreaId).HasMaxLength(36); e.HasOne<GenPower.Client.Models.Entities.GeneratorCopy>().WithMany().HasForeignKey(x => x.GeneratorId).OnDelete(DeleteBehavior.Cascade); });
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            if (entity.FindProperty("Version") is { } version)
                version.IsConcurrencyToken = true;
        modelBuilder.Entity<ApplicationUser>().ToTable("resident_asp_net_users");
        modelBuilder.Entity<ResidentRole>().ToTable("resident_asp_net_roles");
        modelBuilder.Entity<IdentityUserRole<string>>().ToTable("resident_asp_net_user_roles");
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("resident_asp_net_user_claims");
        modelBuilder.Entity<IdentityRoleClaim<string>>().ToTable("resident_asp_net_role_claims");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("resident_asp_net_user_logins");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("resident_asp_net_user_tokens");
        modelBuilder.Entity<ApplicationUser>().Property(x => x.Id).HasMaxLength(255);
        modelBuilder.Entity<ResidentRole>().Property(x => x.Id).HasMaxLength(255);
        modelBuilder.Entity<IdentityUserLogin<string>>().Property(x => x.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserLogin<string>>().Property(x => x.ProviderKey).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>().Property(x => x.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>().Property(x => x.Name).HasMaxLength(128);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.LockoutEnd).HasConversion(
            v => v.HasValue ? v.Value.UtcDateTime : (DateTime?)null,
            v => v.HasValue ? new DateTimeOffset(DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)) : (DateTimeOffset?)null);
    }
}
