using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace GenPower.Client.Security.Jwt;

internal static class JwtSessionCookies
{
    private const string Issuer = "GenPower";

    public static IServiceCollection AddJwtSessionCookies(this IServiceCollection services, string keyDirectory)
    {
        services.AddSingleton(provider => LoadSigningKey(provider.GetRequiredService<IDataProtectionProvider>(), keyDirectory));
        foreach (var scheme in new[] { PortalAuthentication.Resident, PortalAuthentication.Management })
        {
            services.AddOptions<CookieAuthenticationOptions>(scheme)
                .Configure<IDataProtectionProvider, SymmetricSecurityKey>((options, protection, key) =>
                {
                    options.Cookie.HttpOnly = true;
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.TicketDataFormat = new JwtSessionTicketFormat(Issuer, scheme, key, protection);
                });
        }
        return services;
    }

    private static SymmetricSecurityKey LoadSigningKey(IDataProtectionProvider protection, string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "jwt-session.key");
        var protector = protection.CreateProtector("JwtSessionSigningKey", Issuer, "v1");
        if (!File.Exists(path))
        {
            // Publish a complete, encrypted key only once if multiple workers start against the same key ring.
            var candidate = Path.Combine(directory, $"jwt-session-{Guid.NewGuid():N}.tmp");
            try
            {
                File.WriteAllBytes(candidate, protector.Protect(RandomNumberGenerator.GetBytes(32)));
                File.Move(candidate, path);
            }
            catch (IOException) when (File.Exists(path))
            {
                // Another worker persisted the key first.
            }
            finally
            {
                File.Delete(candidate);
            }
        }
        return new SymmetricSecurityKey(protector.Unprotect(File.ReadAllBytes(path)));
    }
}
