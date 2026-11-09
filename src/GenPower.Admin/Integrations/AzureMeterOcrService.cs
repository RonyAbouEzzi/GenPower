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
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint.TrimEnd('/') + "/computervision/imageanalysis:analyze?api-version=2024-02-01&features=read");
            request.Headers.Add("Ocp-Apim-Subscription-Key", key);
            request.Content = new ByteArrayContent(image);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            using var response = await http.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return Parse(document.RootElement);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("OCR unavailable: {ErrorType}", ex.GetType().Name);
            return new(null, null, "OCR unavailable. Enter and verify the reading manually.");
        }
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
                || detectedLines.ValueKind != JsonValueKind.Array) continue;
            foreach (var line in detectedLines.EnumerateArray())
            {
                if (lines.Count >= 128) break;
                if (line.ValueKind != JsonValueKind.Object) continue;
                var words = new List<MeterOcrWord>();
                if (line.TryGetProperty("words", out var detectedWords) && detectedWords.ValueKind == JsonValueKind.Array)
                    foreach (var word in detectedWords.EnumerateArray())
                    {
                        if (word.ValueKind != JsonValueKind.Object || !word.TryGetProperty("text", out var text)
                            || text.ValueKind != JsonValueKind.String) continue;
                        var confidence = word.TryGetProperty("confidence", out var c) && c.ValueKind == JsonValueKind.Number
                            && c.TryGetDecimal(out var value) ? Math.Clamp(value, 0, 1) : 0;
                        words.Add(new(text.GetString() ?? "", confidence));
                    }
                var content = line.TryGetProperty("text", out var raw) && raw.ValueKind == JsonValueKind.String
                    ? raw.GetString() ?? "" : string.Join(' ', words.Select(x => x.Text));
                lines.Add(new(content, words));
            }
        }
        return MeterImageAnalyzer.SuggestReading(lines);
    }
}
