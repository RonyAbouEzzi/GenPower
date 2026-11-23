using System.Net.Http.Headers;
using System.Text.Json;
namespace GenPower.Admin.Integrations;
/// <summary>Real Azure Image Analysis Read integration. A suggestion always requires human confirmation.</summary>
public sealed class AzureMeterOcrService(HttpClient http, IConfiguration configuration, ILogger<AzureMeterOcrService> logger) : IMeterOcrService
{
    public async Task<MeterOcrResult> ReadAsync(byte[] image, string contentType, CancellationToken ct)
    {
        var endpoint = configuration["Ocr:Endpoint"];
        var key = configuration["Ocr:ApiKey"];
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(key))
            return new(null, null, "OCR not configured. Enter and verify the reading manually.");
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https")
            return new(null, null, "OCR endpoint must use HTTPS.");
        try
        {
            var result = await ReadImageAsync(image, endpoint, key, ct);
            var focusedCalls = 0;
            return await MechanicalMeterReader.EnhanceAsync(image, result,
                async (crop, token) =>
                {
                    if (++focusedCalls > 8)
                        return new(null, null, "Focused OCR limit reached. Verify the display manually.");
                    try
                    {
                        return await ReadImageAsync(crop, endpoint, key, token);
                    }
                    catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !token.IsCancellationRequested)
                    {
                        logger.LogWarning("Focused meter OCR unavailable: {ErrorType}", ex.GetType().Name);
                        return new(null, null, "Focused OCR unavailable. Verify the display manually.");
                    }
                }, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("OCR unavailable: {ErrorType}", ex.GetType().Name);
            return new(null, null, "OCR unavailable. Enter and verify the reading manually.");
        }
    }
    private async Task<MeterOcrResult> ReadImageAsync(byte[] image, string endpoint, string key, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint.TrimEnd('/') + "/computervision/imageanalysis:analyze?api-version=2024-02-01&features=read");
        request.Headers.Add("Ocp-Apim-Subscription-Key", key);
        request.Content = new ByteArrayContent(image);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return Parse(document.RootElement);
    }

    private static MeterOcrBox? Box(JsonElement element)
    {
        if (!element.TryGetProperty("boundingPolygon", out var polygon) || polygon.ValueKind != JsonValueKind.Array)
            return null;
        var points = new List<(double X, double Y)>();
        foreach (var point in polygon.EnumerateArray())
            if (point.ValueKind == JsonValueKind.Object && point.TryGetProperty("x", out var x) && point.TryGetProperty("y", out var y)
                && x.TryGetDouble(out var px) && y.TryGetDouble(out var py) && double.IsFinite(px) && double.IsFinite(py))
                points.Add((px, py));
        return points.Count < 4 ? null : new(points.Min(p => p.X), points.Min(p => p.Y),
            points.Max(p => p.X) - points.Min(p => p.X), points.Max(p => p.Y) - points.Min(p => p.Y));
    }

    public static MeterOcrResult Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("readResult", out var read)
            || read.ValueKind != JsonValueKind.Object || !read.TryGetProperty("blocks", out var blocks)
            || blocks.ValueKind != JsonValueKind.Array)
            return new(null, null, "No readable digits found. Enter the reading manually.");
        var lines = new List<MeterOcrLine>();
        foreach (var block in blocks.EnumerateArray())
        {
            if (block.ValueKind != JsonValueKind.Object || !block.TryGetProperty("lines", out var detectedLines)
                || detectedLines.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var line in detectedLines.EnumerateArray())
            {
                if (lines.Count >= 128)
                    break;
                if (line.ValueKind != JsonValueKind.Object)
                    continue;
                var words = new List<MeterOcrWord>();
                if (line.TryGetProperty("words", out var detectedWords) && detectedWords.ValueKind == JsonValueKind.Array)
                    foreach (var word in detectedWords.EnumerateArray())
                    {
                        if (word.ValueKind != JsonValueKind.Object || !word.TryGetProperty("text", out var text)
                            || text.ValueKind != JsonValueKind.String)
                            continue;
                        var confidence = word.TryGetProperty("confidence", out var c) && c.ValueKind == JsonValueKind.Number
                            && c.TryGetDecimal(out var value) ? Math.Clamp(value, 0, 1) : 0;
                        words.Add(new(text.GetString() ?? "", confidence, Box(word)));
                    }
                var content = line.TryGetProperty("text", out var raw) && raw.ValueKind == JsonValueKind.String
                    ? raw.GetString() ?? "" : string.Join(' ', words.Select(x => x.Text));
                lines.Add(new(content, words, Box(line)));
            }
        }
        var width = 0;
        var height = 0;
        if (root.TryGetProperty("metadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object)
        {
            if (metadata.TryGetProperty("width", out var w))
                w.TryGetInt32(out width);
            if (metadata.TryGetProperty("height", out var h))
                h.TryGetInt32(out height);
        }
        return MeterImageAnalyzer.SuggestReading(lines) with
        {
            Width = width,
            Height = height
        };
    }
}
