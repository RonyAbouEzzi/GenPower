namespace GenPower.Admin.Integrations;

public sealed record MeterOcrBox(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}
public sealed record MeterOcrWord(string Text, decimal Confidence, MeterOcrBox? Box = null);
public sealed record MeterOcrLine(string Text, IReadOnlyList<MeterOcrWord> Words, MeterOcrBox? Box = null);
public sealed record MeterCounterCandidate(string MeterNumber, decimal? Value, decimal? Confidence, string Status);
public sealed record MeterOcrResult(decimal? SuggestedValue, decimal? Confidence, string Status,
    IReadOnlyList<MeterOcrLine>? Lines = null, int Width = 0, int Height = 0,
    IReadOnlyList<MeterCounterCandidate>? Counters = null);
public interface IMeterOcrService
{
    Task<MeterOcrResult> ReadAsync(byte[] image, string contentType, CancellationToken ct);
}
