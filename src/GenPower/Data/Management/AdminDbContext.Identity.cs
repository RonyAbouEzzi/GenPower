using GenPower.Admin.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Data;

public partial class AdminDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<GenPower.Admin.Models.Entities.OutboxMessage>().ToTable("genpower_local_outbox");
        modelBuilder.Entity<GenPower.Admin.Models.Entities.ProcessedMessage>().ToTable("genpower_local_processed");
        modelBuilder.Entity<GenPower.Admin.Models.Entities.MessageLog>().ToTable("management_message_logs");

        ConfigureScope(modelBuilder);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.ManagerId).HasMaxLength(255);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.DisplayName).HasMaxLength(100);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.BusinessName).HasMaxLength(100);
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            if (entity.FindProperty("Version") is { } version)
                version.IsConcurrencyToken = true;
        modelBuilder.Entity<ApplicationUser>().ToTable("management_asp_net_users");
        modelBuilder.Entity<ManagementRole>().ToTable("management_asp_net_roles");
        modelBuilder.Entity<IdentityUserRole<string>>().ToTable("management_asp_net_user_roles");
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("management_asp_net_user_claims");
        modelBuilder.Entity<IdentityRoleClaim<string>>().ToTable("management_asp_net_role_claims");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("management_asp_net_user_logins");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("management_asp_net_user_tokens");
        modelBuilder.Entity<ApplicationUser>().Property(x => x.Id).HasMaxLength(255);
        modelBuilder.Entity<ManagementRole>().Property(x => x.Id).HasMaxLength(255);
        modelBuilder.Entity<IdentityUserLogin<string>>().Property(x => x.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserLogin<string>>().Property(x => x.ProviderKey).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>().Property(x => x.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>().Property(x => x.Name).HasMaxLength(128);
        modelBuilder.Entity<ApplicationUser>().Property(x => x.LockoutEnd).HasConversion(
            v => v.HasValue ? v.Value.UtcDateTime : (DateTime?)null,
            v => v.HasValue ? new DateTimeOffset(DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)) : (DateTimeOffset?)null);
    }
}
