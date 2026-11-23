using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using GenPower.Client.Security.Jwt;
using GenPower.Client.Data;
using GenPower.Admin.Data;
using ResidentUser = GenPower.Client.Models.ApplicationUser;
using ManagementUser = GenPower.Admin.Models.ApplicationUser;

namespace GenPower.Client.Security;

public static class PortalAuthentication
{
    public const string Resident = "GenPower.Resident";
    public const string Management = "GenPower.Management";
    public const string ResidentAccess = "ResidentPortal";
    public const string ManagementAccess = "ManagementWorkspace";

    public static IServiceCollection AddGenPowerIdentity(this IServiceCollection services, string keyDirectory)
    {
        void Options(IdentityOptions o)
        {
            o.User.RequireUniqueEmail = true;
            o.Password.RequiredLength = 10;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        }
        services.AddIdentityCore<ResidentUser>(Options).AddRoles<GenPower.Client.Models.ResidentRole>()
            .AddEntityFrameworkStores<ClientDbContext>().AddSignInManager().AddDefaultTokenProviders();
        services.AddIdentityCore<ManagementUser>(Options).AddRoles<GenPower.Admin.Models.ManagementRole>()
            .AddEntityFrameworkStores<AdminDbContext>().AddSignInManager().AddDefaultTokenProviders();
        services.AddScoped<IUserClaimsPrincipalFactory<ManagementUser>, GenPower.Admin.Security.ManagerClaimsFactory>();
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        services.AddScoped<SecurityStampValidator<ResidentUser>>();
        services.AddScoped<SecurityStampValidator<ManagementUser>>();
        services.AddScoped<SignInManager<ResidentUser>>(p =>
        {
            var manager = ActivatorUtilities.CreateInstance<SignInManager<ResidentUser>>(p);
            manager.AuthenticationScheme = Resident;
            return manager;
        });
        services.AddScoped<SignInManager<ManagementUser>>(p =>
        {
            var manager = ActivatorUtilities.CreateInstance<SignInManager<ManagementUser>>(p);
            manager.AuthenticationScheme = Management;
            return manager;
        });
        services.AddAuthentication(o => { o.DefaultScheme = "GenPower.Portal"; o.DefaultChallengeScheme = "GenPower.Portal"; })
            .AddPolicyScheme("GenPower.Portal", "Select the requested GenPower portal", o => o.ForwardDefaultSelector =
                context => context.Request.Path.StartsWithSegments("/Management", StringComparison.OrdinalIgnoreCase) ? Management : Resident)
            .AddCookie(Resident, o => Configure<ResidentUser>(o, "GenPower.Client.Auth", "/Account/Login", "/Home/AccessDenied"))
            .AddCookie(Management, o => Configure<ManagementUser>(o, "GenPower.Management.Auth", "/Management/Account/Login", "/Management/Home/AccessDenied"))
            .AddCookie(IdentityConstants.ExternalScheme, o => o.Cookie.Name = "GenPower.External")
            .AddCookie(IdentityConstants.TwoFactorRememberMeScheme, o => o.Cookie.Name = "GenPower.TwoFactor.Remember")
            .AddCookie(IdentityConstants.TwoFactorUserIdScheme, o => o.Cookie.Name = "GenPower.TwoFactor.User");
        services.AddJwtSessionCookies(keyDirectory);
        services.AddAuthorization(options =>
        {
            options.AddPolicy(ResidentAccess, policy => policy.AddAuthenticationSchemes(Resident)
                .RequireAuthenticatedUser().RequireRole("Customer"));
            options.AddPolicy(ManagementAccess, policy => policy.AddAuthenticationSchemes(Management)
                .RequireAuthenticatedUser().RequireRole("Admin", "Manager", "Staff", "Collector"));
            options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().Build();
        });
        return services;
    }
    private static void Configure<TUser>(CookieAuthenticationOptions options, string cookie, string login, string denied) where TUser : class
    {
        options.Cookie.Name = cookie;
        options.Cookie.HttpOnly = true;
        options.LoginPath = login;
        options.AccessDeniedPath = denied;
        options.Events.OnValidatePrincipal = context => context.HttpContext.RequestServices.GetRequiredService<SecurityStampValidator<TUser>>().ValidateAsync(context);
    }
}
