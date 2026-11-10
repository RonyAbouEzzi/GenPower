namespace GenPower.Contracts;

/// <summary>Validation for optional browser-loaded plan pictures. Image contents are never fetched by the server.</summary>
public static class PlanImageUrls
{
    public const int MaxLength = 2048;
    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static bool IsAllowed(string? value)
    {
        var url = Normalize(value);
        return url is null || url.Length <= MaxLength && !url.Any(char.IsControl)
            && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 && uri.Host.Length > 0;
    }
}
