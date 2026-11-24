using GenPower.Contracts;
using SkiaSharp;

namespace GenPower.Admin.Services;

public sealed class PlanImageStorage(IWebHostEnvironment environment)
{
    private string DirectoryPath => Path.Combine(environment.ContentRootPath, "App_Data", "PlanImages");

    public async Task<string> SaveAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > 5 * 1024 * 1024)
            throw new BusinessRuleException("Choose a JPEG, PNG, or WebP image no larger than 5 MB.");

        using var input = new MemoryStream();
        await file.CopyToAsync(input, ct);
        var bytes = input.ToArray();
        using var codec = SKCodec.Create(new MemoryStream(bytes));
        var extension = codec?.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => ".jpg",
            SKEncodedImageFormat.Png => ".png",
            SKEncodedImageFormat.Webp => ".webp",
            _ => null
        };
        if (codec is null || extension is null || (long)codec.Info.Width * codec.Info.Height > 24_000_000)
            throw new BusinessRuleException("Choose a valid JPEG, PNG, or WebP image up to 24 megapixels.");
        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null)
            throw new BusinessRuleException("The image could not be opened. Choose another photo.");

        var name = Guid.NewGuid().ToString("N") + extension;
        Directory.CreateDirectory(DirectoryPath);
        await File.WriteAllBytesAsync(Path.Combine(DirectoryPath, name), bytes, ct);
        return PlanImageUrls.UploadPrefix + name;
    }

    public string? Resolve(string fileName) => PlanImageUrls.ContentType(fileName) is null
        ? null : Path.Combine(DirectoryPath, fileName);
}
