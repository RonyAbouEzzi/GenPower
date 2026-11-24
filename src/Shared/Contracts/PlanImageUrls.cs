namespace GenPower.Contracts;

/// <summary>Validation for saved plan image URLs.</summary>
public static class PlanImageUrls
{
    public const int MaxLength = 2048;
    public const string UploadPrefix = "/plan-images/";
    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static bool IsAllowed(string? value) => IsExternalAllowed(value) || IsStored(value);

    public static bool IsStored(string? value) => value is not null && value.StartsWith(UploadPrefix, StringComparison.Ordinal)
        && ContentType(value[UploadPrefix.Length..]) is not null;

    public static string? ContentType(string fileName)
    {
        if (fileName.Length is < 36 or > 37 || !Guid.TryParseExact(fileName[..32], "N", out _))
            return null;
        return fileName[32..] switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };
    }

    public static bool IsExternalAllowed(string? value)
    {
        var url = Normalize(value);
        return url is null || url.Length <= MaxLength && !url.Any(char.IsControl)
            && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 && uri.Host.Length > 0;
    }
}
