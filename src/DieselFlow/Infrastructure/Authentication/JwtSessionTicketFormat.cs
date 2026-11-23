using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;

namespace DieselManagement.Web.Infrastructure.Authentication;

internal sealed class JwtSessionTicketFormat : ISecureDataFormat<AuthenticationTicket>
{
    private const string TicketClaim = "session_ticket";
    private readonly string issuer;
    private readonly string scheme;
    private readonly TicketDataFormat privateTicket;
    private readonly SigningCredentials signingCredentials;
    private readonly TokenValidationParameters validation;
    private readonly JwtSecurityTokenHandler handler = new() { MapInboundClaims = false, MaximumTokenSizeInBytes = 16 * 1024 };

    public JwtSessionTicketFormat(string issuer, string scheme, SymmetricSecurityKey key, IDataProtectionProvider protection)
    {
        this.issuer = issuer;
        this.scheme = scheme;
        privateTicket = new TicketDataFormat(protection.CreateProtector("JwtSessionTicket", issuer, scheme, "v1"));
        signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        validation = new TokenValidationParameters
        {
            ValidIssuer = issuer, ValidateIssuer = true,
            ValidAudience = scheme, ValidateAudience = true, IgnoreTrailingSlashWhenValidatingAudience = false,
            IssuerSigningKey = key, ValidateIssuerSigningKey = true, RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256], ValidTypes = ["JWT"],
            RequireExpirationTime = true, ValidateLifetime = true, ClockSkew = TimeSpan.Zero
        };
    }

    public string Protect(AuthenticationTicket data) => Protect(data, null);

    public string Protect(AuthenticationTicket data, string? purpose)
    {
        var subject = data.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(subject) || data.AuthenticationScheme != scheme ||
            data.Properties.IssuedUtc is not { } issued || data.Properties.ExpiresUtc is not { } expires)
            throw new InvalidOperationException("A JWT session requires a user, its sign-in scheme and a session lifetime.");

        // Preserve Identity's security stamp and persistent-login settings inside the encrypted ticket.
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(TicketClaim, privateTicket.Protect(data, purpose))
        };
        claims.AddRange(data.Principal.FindAll(ClaimTypes.Role).Select(role => new Claim("role", role.Value)));
        var token = handler.CreateJwtSecurityToken(issuer, scheme, new ClaimsIdentity(claims),
            issued.UtcDateTime, expires.UtcDateTime, issued.UtcDateTime, signingCredentials);
        return handler.WriteToken(token);
    }

    public AuthenticationTicket? Unprotect(string? protectedText) => Unprotect(protectedText, null);

    public AuthenticationTicket? Unprotect(string? protectedText, string? purpose)
    {
        if (string.IsNullOrEmpty(protectedText))
            return null;
        try
        {
            var principal = handler.ValidateToken(protectedText, validation, out var validated);
            var encrypted = principal.FindFirstValue(TicketClaim);
            if (validated is not JwtSecurityToken token || string.IsNullOrWhiteSpace(token.Subject) || encrypted is null)
                return null;
            var ticket = privateTicket.Unprotect(encrypted, purpose);
            return ticket?.AuthenticationScheme == scheme && ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier) == token.Subject
                ? ticket : null;
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException or FormatException)
        {
            return null;
        }
    }
}
