using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using GenPower.Client.Security.Jwt;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;

namespace GenPower.Tests;

public sealed class JwtSessionTests
{
    private readonly EphemeralDataProtectionProvider protection = new();
    private readonly SymmetricSecurityKey signingKey = new(RandomNumberGenerator.GetBytes(32));
    private const string Resident = "GenPower.Resident";

    [Fact]
    public void Session_round_trips_the_authenticated_role_and_private_ticket()
    {
        var format = new JwtSessionTicketFormat("GenPower", Resident, signingKey, protection);
        var original = Ticket(DateTimeOffset.UtcNow.AddHours(1));
        var encoded = format.Protect(original, "binding");
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(encoded);

        Assert.Equal("GenPower", jwt.Issuer);
        Assert.Equal(Resident, Assert.Single(jwt.Audiences));
        Assert.Equal("resident-1", jwt.Subject);
        Assert.Contains(jwt.Claims, c => c.Type == "role" && c.Value == "Customer");
        Assert.DoesNotContain(jwt.Claims, c => c.Value == "private-security-stamp");
        var restored = Assert.IsType<AuthenticationTicket>(format.Unprotect(encoded, "binding"));
        Assert.True(restored.Principal.IsInRole("Customer"));
        Assert.Equal(original.Properties.ExpiresUtc, restored.Properties.ExpiresUtc);
        Assert.True(restored.Properties.IsPersistent);
        Assert.Null(format.Unprotect(encoded, "wrong-binding"));
    }

    [Fact]
    public void Expired_tampered_and_cross_portal_tokens_are_rejected()
    {
        var format = new JwtSessionTicketFormat("GenPower", Resident, signingKey, protection);
        var token = format.Protect(Ticket(DateTimeOffset.UtcNow.AddHours(1)));
        var management = new JwtSessionTicketFormat("GenPower", "GenPower.Management", signingKey, protection);
        var otherApp = new JwtSessionTicketFormat("DieselFlow", Resident, signingKey, protection);
        var otherKey = new JwtSessionTicketFormat("GenPower", Resident, new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)), protection);
        var parts = token.Split('.');
        parts[1] = Base64UrlEncoder.Encode(Base64UrlEncoder.Decode(parts[1]).Replace("Customer", "Admin", StringComparison.Ordinal));

        Assert.Null(management.Unprotect(token));
        Assert.Null(otherApp.Unprotect(token));
        Assert.Null(otherKey.Unprotect(token));
        Assert.Null(format.Unprotect(string.Join('.', parts)));
        Assert.Null(format.Unprotect(format.Protect(Ticket(DateTimeOffset.UtcNow.AddMinutes(-1)))));
        Assert.Null(format.Unprotect("invalid-session"));
    }

    private static AuthenticationTicket Ticket(DateTimeOffset expires)
    {
        var identity = new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, "resident-1"),
            new(ClaimTypes.Role, "Customer"),
            new("AspNet.Identity.SecurityStamp", "private-security-stamp")
        ], Resident);
        var properties = new AuthenticationProperties
        {
            IssuedUtc = expires.AddHours(-2), ExpiresUtc = expires, IsPersistent = true
        };
        return new AuthenticationTicket(new ClaimsPrincipal(identity), properties, Resident);
    }
}
