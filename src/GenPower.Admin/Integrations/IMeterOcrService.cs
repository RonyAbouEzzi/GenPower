namespace GenPower.Admin.Integrations;

public sealed record MeterOcrWord(string Text, decimal Confidence);
public sealed record MeterOcrLine(string Text, IReadOnlyList<MeterOcrWord> Words);
public sealed record MeterOcrResult(decimal? SuggestedValue, decimal? Confidence, string Status,
    IReadOnlyList<MeterOcrLine>? Lines = null);
public interface IMeterOcrService
{
    Task<MeterOcrResult> ReadAsync(byte[] image, string contentType, CancellationToken ct);
}
