using System.Text.RegularExpressions;
namespace GenPower.Admin.Services;

public sealed class MeterPhotoStorage(IWebHostEnvironment environment)
{
    private string DirectoryPath => Path.Combine(environment.ContentRootPath, "App_Data", "MeterPhotos");
    private string StagingPath => Path.Combine(DirectoryPath, "Staged");
    private static long nextCleanup;

    public Task<(string FileName, byte[] Bytes, string ContentType)> SaveAsync(IFormFile file, CancellationToken ct) =>
        SaveAsync(file, DirectoryPath, ct);

    public async Task<(string FileName, byte[] Bytes, string ContentType)> StageAsync(IFormFile file, CancellationToken ct)
    {
        var stored = await SaveAsync(file, StagingPath, ct);
        PruneExpiredScans();
        return stored;
    }

    private static async Task<(string FileName, byte[] Bytes, string ContentType)> SaveAsync(IFormFile file, string directory, CancellationToken ct)
    {
        if (file.Length <= 0 || file.Length > 5 * 1024 * 1024)
            throw new BusinessRuleException("Upload a JPEG or PNG no larger than 5 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        var bytes = stream.ToArray();
        var png = bytes.Length > 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var jpeg = bytes.Length > 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255;
        if (!png && !jpeg)
            throw new BusinessRuleException("Only actual JPEG or PNG images are accepted.");
        Directory.CreateDirectory(directory);
        var name = Guid.NewGuid().ToString("N") + (png ? ".png" : ".jpg");
        await File.WriteAllBytesAsync(Path.Combine(directory, name), bytes, ct);
        return (name, bytes, png ? "image/png" : "image/jpeg");
    }
    public string Resolve(string name, bool staged = false)
    {
        if (!Regex.IsMatch(name, @"^[a-f0-9]{32}\.(png|jpg)$"))
            throw new BusinessRuleException("Invalid stored image name.");
        return Path.Combine(staged ? StagingPath : DirectoryPath, name);
    }

    public void KeepScan(string name)
    {
        try
        {
            File.Copy(Resolve(name, staged: true), Resolve(name), overwrite: true);
        }
        catch (FileNotFoundException)
        {
            throw new BusinessRuleException("This photo review has expired. Read the photo again.");
        }
    }

    private void PruneExpiredScans()
    {
        var now = DateTime.UtcNow;
        var scheduled = Interlocked.Read(ref nextCleanup);
        if (now.Ticks < scheduled || Interlocked.CompareExchange(ref nextCleanup, now.AddHours(1).Ticks, scheduled) != scheduled)
            return;
        foreach (var path in Directory.EnumerateFiles(StagingPath))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(path) < now.AddHours(-2)) File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
