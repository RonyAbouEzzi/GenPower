using GenPower.Client.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Data;

public partial class ClientDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<GenPower.Client.Models.Entities.CustomerProfile>().Property(x => x.Latitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.CustomerProfile>().Property(x => x.Longitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.AreaCopy>().Property(x => x.Latitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.AreaCopy>().Property(x => x.Longitude).HasColumnType("double");
        modelBuilder.Entity<GenPower.Client.Models.Entities.CustomerProfile>().Property(x => x.AreaId).HasMaxLength(36);
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanCopy>().Property(x => x.ManagerId).HasMaxLength(255);
        modelBuilder.Entity<GenPower.Client.Models.Entities.PlanChangeRequest>().Property(x => x.GeneratorId).HasMaxLength(36);
        modelBuilder.Entity<GenPower.Client.Models.Entities.AreaCopy>(e => { e.ToTable("area_copies"); e.HasKey(x => x.Id); e.Property(x => x.Id).HasMaxLength(36); e.Property(x => x.Name).HasMaxLength(100); });
        modelBuilder.Entity<GenPower.Client.Models.Entities.GeneratorCopy>(e => { e.ToTable("generator_copies"); e.HasKey(x => x.Id); e.Property(x => x.Id).HasMaxLength(36); e.Property(x => x.Name).HasMaxLength(100); e.Property(x => x.Location).HasMaxLength(200); e.Property(x => x.ManagerId).HasMaxLength(255); e.Property(x => x.ManagerName).HasMaxLength(100); });
        modelBuilder.Entity<GenPower.Client.Models.Entities.GeneratorAreaCopy>(e => { e.ToTable("generator_area_copies"); e.HasKey(x => new { x.GeneratorId, x.AreaId }); e.Property(x => x.GeneratorId).HasMaxLength(36); e.Property(x => x.AreaId).HasMaxLength(36); e.HasOne<GenPower.Client.Models.Entities.GeneratorCopy>().WithMany().HasForeignKey(x => x.GeneratorId).OnDelete(DeleteBehavior.Cascade); });
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            if (entity.FindProperty("Version") is { } version)
                version.IsConcurrencyToken = true;
        modelBuilder.Entity<ApplicationUser>().ToTable("asp_net_users");
        modelBuilder.Entity<IdentityRole>().ToTable("asp_net_roles");
        modelBuilder.Entity<IdentityUserRole<string>>().ToTable("asp_net_user_roles");
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("asp_net_user_claims");
        modelBuilder.Entity<IdentityRoleClaim<string>>().ToTable("asp_net_role_claims");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("asp_net_user_logins");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("asp_net_user_tokens");
        modelBuilder.Entity<ApplicationUser>().Property(x => x.Id).HasMaxLength(255);
        modelBuilder.Entity<IdentityRole>().Property(x => x.Id).HasMaxLength(255);
        modelBuilder.Entity<IdentityUserLogin<string>>().Property(x => x.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserLogin<string>>().Property(x => x.ProviderKey).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>().Property(x => x.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>().Property(x => x.Name).HasMaxLength(128);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.LockoutEnd).HasConversion(
            v => v.HasValue ? v.Value.UtcDateTime : (DateTime?)null,
            v => v.HasValue ? new DateTimeOffset(DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)) : (DateTimeOffset?)null);
    }
}
