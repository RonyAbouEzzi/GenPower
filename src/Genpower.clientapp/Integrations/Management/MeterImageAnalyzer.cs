using System.Globalization;
using System.Text.RegularExpressions;

namespace GenPower.Admin.Integrations;

public sealed record MeterIdentity(string Id, string Number);
public sealed record MeterImageAnalysis(string? MeterId, string? MeterNumber, decimal? Value,
    decimal? Confidence, string Status, bool AmbiguousMeter = false, IReadOnlyList<string>? UnassignedMeterNumbers = null);

/// <summary>Identifies a registered meter before interpreting the other digits as kWh.</summary>
public static class MeterImageAnalyzer
{
    private static readonly Regex SerialLabel = new(@"\b(?:meter\s*(?:no\.?|number|id|serial)|serial(?:\s*(?:no\.?|number))?|s\s*/\s*n)\b|^\s*(?:No\.?|N[°º])\s*[:#]?\s*(?=\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex SerialLabelOnly = new(@"^(?:meter\s*(?:no\.?|number|id|serial)|serial(?:\s*(?:no\.?|number))?|s\s*/\s*n|No\.?|N[°º])\s*[:#.]*\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex PrintedSerial = new(@"^(?:\d(?:[\d -]*\d)?|[\p{L}\p{N}]+(?:[-_/.][\p{L}\p{N}]+)*)$", RegexOptions.CultureInvariant);
    private static readonly Regex Rating = new(@"\b(?:volts?|hz|hertz|amps?|amperes?|voltage|model|manufactured|year)\b|\d\s*(?:V|A)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Number = new(@"^(?<value>\d{1,11}(?:\.\d{1,3})?)\s*(?:kWh)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static MeterImageAnalysis Analyze(MeterOcrResult result, IEnumerable<MeterIdentity> registered)
    {
        var meters = registered.ToArray();
        if (result.Counters is { Count: > 0 })
            return AnalyzeCounters(result, meters);
        var lines = result.Lines ?? [];
        var matches = new Dictionary<string, (MeterIdentity Meter, HashSet<int> Lines)>();
        foreach (var meter in meters)
        {
            var normalized = string.Concat(meter.Number.Where(char.IsLetterOrDigit));
            if (normalized.Length == 0)
                continue;
            var pattern = @"(?<![\p{L}\p{N}])" + string.Join(@"[\s\-_/.:]*", normalized.Select(c => Regex.Escape(c.ToString()))) + @"(?![\p{L}\p{N}])";
            for (var i = 0; i < lines.Count; i++)
            {
                var serialContext = SerialLabel.IsMatch(lines[i].Text) || (i > 0 && SerialLabelOnly.IsMatch(lines[i - 1].Text.Trim()));
                // A numeric LCD value alone must never identify a customer's meter.
                if (normalized.All(char.IsDigit) && !serialContext)
                    continue;
                if (!Regex.IsMatch(lines[i].Text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    continue;
                if (!matches.TryGetValue(meter.Id, out var match))
                    match = (meter, []);
                match.Lines.Add(i);
                matches[meter.Id] = match;
            }
        }
        if (matches.Count > 1)
            return new(null, null, null, null, "Multiple registered meters were detected. Upload a photo showing one meter or enter its exact number for review.", true);
        var excluded = matches.Count == 1 ? matches.Values.Single().Lines : new HashSet<int>();
        var reading = SuggestReading(lines, excluded);
        if (matches.Count == 0)
            return Unmatched(result, meters, reading.SuggestedValue, reading.Confidence,
                (lines.Count == 0 ? result.Status + " " : "") + "No assigned meter was identified. Enter the exact meter number or upload a clearer photo.");
        var found = matches.Values.Single().Meter;
        return new(found.Id, found.Number, reading.SuggestedValue, reading.Confidence, reading.Status);
    }

    public static string NormalizeNumber(string number) => string.Concat(number.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static MeterImageAnalysis AnalyzeCounters(MeterOcrResult result, IReadOnlyList<MeterIdentity> registered)
    {
        var counters = result.Counters!;
        var matches = registered.Where(m => counters.Any(c => c.MeterNumber.Length > 0
            && NormalizeNumber(c.MeterNumber) == NormalizeNumber(m.Number))).ToList();
        if (matches.Count > 1)
            return new(null, null, null, null, "Multiple assigned meters were detected. Enter the exact meter number to load its resident and its own reading.", true);
        if (matches.Count == 0)
            return Unmatched(result, registered, null, null,
                "No assigned meter was identified. Enter the exact meter number printed after NO. or upload a clearer photo.");
        var meter = matches[0];
        var found = counters.Where(c => NormalizeNumber(c.MeterNumber) == NormalizeNumber(meter.Number)).ToList();
        if (found.Count != 1)
            return new(meter.Id, meter.Number, null, null, "The meter appears more than once. Enter its reading manually.");
        var counter = found[0];
        return new(meter.Id, meter.Number, counter.Value, counter.Confidence, counter.Status);
    }

    private static MeterImageAnalysis Unmatched(MeterOcrResult result, IReadOnlyList<MeterIdentity> registered,
        decimal? suggested, decimal? confidence, string status)
    {
        var labelledNumbers = ReadLabelledSerials(result)
            .Concat((result.Counters ?? []).Select(counter => counter.MeterNumber))
            .Where(number => number.Length is >= 3 and <= 80 && NormalizeNumber(number).Length > 0)
            .DistinctBy(NormalizeNumber).ToArray();
        var assignedNumbers = registered.Select(meter => NormalizeNumber(meter.Number)).ToHashSet();
        if (labelledNumbers.Length > 0 && labelledNumbers.All(number => !assignedNumbers.Contains(NormalizeNumber(number))))
            return new(null, null, null, null, "No active meter assignment was found for the detected number.",
                UnassignedMeterNumbers: labelledNumbers.Take(4).ToArray());
        return new(null, null, suggested, confidence, status);
    }

    private static IEnumerable<string> ReadLabelledSerials(MeterOcrResult result)
    {
        var lines = result.Lines ?? [];
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.Box is { } box && (box.X < 3 || result.Width > 0 && box.Right > result.Width - 3)) continue;
            var text = line.Text.Trim();
            var label = SerialLabel.Match(text);
            var serial = label.Success && label.Index == 0 ? text[label.Length..].TrimStart(' ', '.', ':', '#')
                : index > 0 && SerialLabelOnly.IsMatch(lines[index - 1].Text.Trim()) ? text : "";
            var digitWords = line.Words.Where(word => word.Text.Any(char.IsDigit)).ToArray();
            if (PrintedSerial.IsMatch(serial) && digitWords.Length > 0 && digitWords.All(word => word.Confidence >= .60m))
                yield return serial.Replace(" ", "", StringComparison.Ordinal);
        }
    }

    public static MeterOcrResult SuggestReading(IReadOnlyList<MeterOcrLine> lines, ISet<int>? excluded = null)
    {
        var candidates = new List<(decimal Value, decimal Confidence, bool HasUnit)>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (excluded?.Contains(i) == true || SerialLabel.IsMatch(line.Text) || Rating.IsMatch(line.Text)
                || (i > 0 && SerialLabelOnly.IsMatch(lines[i - 1].Text.Trim())))
                continue;
            foreach (var word in line.Words)
            {
                var match = Number.Match(word.Text.Trim());
                if (!match.Success || word.Confidence < .60m)
                    continue;
                if (decimal.TryParse(match.Groups["value"].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    && value <= 99999999999m)
                    candidates.Add((value, word.Confidence, line.Text.Contains("kWh", StringComparison.OrdinalIgnoreCase)));
            }
        }
        var preferred = candidates.Any(x => x.HasUnit) ? candidates.Where(x => x.HasUnit) : candidates;
        var distinct = preferred.GroupBy(x => x.Value).Select(x => x.OrderByDescending(c => c.Confidence).First()).ToList();
        return distinct.Count switch
        {
            1 => new(distinct[0].Value, distinct[0].Confidence, "Reading suggested from the photo. Verify the meter number and display before confirmation.", lines),
            > 1 => new(null, null, "Multiple numbers could be readings. Enter the correct cumulative kWh value from the display.", lines),
            _ => new(null, null, "No clear reading found. Enter the cumulative kWh value from the photo, not a serial number or electrical rating.", lines)
        };
    }
}
