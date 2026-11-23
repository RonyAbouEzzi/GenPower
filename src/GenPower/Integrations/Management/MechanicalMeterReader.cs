using System.Globalization;
using System.Text.RegularExpressions;
using System.Drawing;
using SkiaSharp;

namespace GenPower.Admin.Integrations;

/// <summary>Rounds mechanical counter readings with a red tenths wheel to whole kWh.</summary>
public static class MechanicalMeterReader
{
    private const string Review = "Verify the rounded reading against the photo. The red digit is tenths of a kWh.";
    private const string Unclear = "A counter digit is unclear. Read it from the photo and enter the rounded whole-kWh value.";
    private static readonly Regex Digits = new(@"^\d{1,11}$", RegexOptions.CultureInvariant);
    private static readonly Regex CounterText = new(@"^(?:\d{1,11}|\d{1,10}\.\d)$", RegexOptions.CultureInvariant);
    private static readonly Regex Serial = new(@"^\s*No\.?\s*[:#]?\s*(?<number>\d(?:[\d\s-]*\d)?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Label = new(@"^\s*No\.?\s*[:#]?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public sealed record CounterWindow(MeterOcrBox Box, IReadOnlyList<MeterOcrWord> Words);

    public static IReadOnlyList<CounterWindow> FindWindows(MeterOcrResult result)
    {
        var lines = result.Lines ?? [];
        var units = lines.SelectMany(l => l.Words).Where(w => w.Box is not null && w.Text.Equals("kWh", StringComparison.OrdinalIgnoreCase)).ToList();
        var found = new List<CounterWindow>();
        foreach (var line in lines)
        {
            var text = Regex.Replace(line.Text, @"\s*kWh\s*$", "", RegexOptions.IgnoreCase);
            var compact = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
            if (!CounterText.IsMatch(compact) || compact.Count(char.IsDigit) < 4)
                continue;
            var words = line.Words.Where(w => w.Box is not null && (CounterText.IsMatch(w.Text)
                || w.Text == "." || (w.Text.Length == 2 && w.Text[0] == '.' && char.IsAsciiDigit(w.Text[1]))))
                .OrderBy(w => w.Box!.X).ToList();
            if (words.Count == 0)
                continue;
            var box = Union(words.Select(w => w.Box!).ToList());
            var height = Math.Max(box.Height, line.Box?.Height ?? 0);
            if (height < 8 || box.Width / height < 2)
                continue;
            var unit = units.Where(w => w.Box!.X >= box.Right - 15 && w.Box.X - box.Right <= height * 3
                && Math.Abs(w.Box.CenterY - box.CenterY) < height * .7).OrderBy(w => w.Box!.X).FirstOrDefault();
            if (unit is null)
                continue;
            var left = Math.Max(0, box.X - height * .12);
            var top = Math.Max(0, box.Y - height * .08);
            found.Add(new(new(left, top, unit.Box!.X - height * .08 - left, height * 1.16), words));
        }
        return found;
    }

    public static async Task<MeterOcrResult> EnhanceAsync(byte[] bytes, MeterOcrResult result,
        Func<byte[], CancellationToken, Task<MeterOcrResult>> readCrop, CancellationToken ct)
    {
        var windows = FindWindows(result);
        if (windows.Count == 0)
            return result;
        if (windows.Count > 4)
            return result with
            {
                SuggestedValue = null,
                Confidence = null,
                Counters = [new("", null, null, "Too many counters are visible. Upload one meter at a time.")]
            };
        // Inspect dimensions before decoding an untrusted upload into memory.
        using var codec = SKCodec.Create(new MemoryStream(bytes));
        var info = codec?.Info;
        if (info is null)
            return result with
            {
                SuggestedValue = null,
                Confidence = null,
                Counters = [new("", null, null, "The image cannot be decoded. Upload a valid JPEG or PNG photo.")]
            };
        if ((long)info.Value.Width * info.Value.Height > 24_000_000)
            return result with
            {
                SuggestedValue = null,
                Confidence = null,
                Counters = [new("", null, null, "The photo is too large to enhance. Upload a closer, smaller meter photo.")]
            };
        if (codec!.EncodedOrigin != SKEncodedOrigin.TopLeft || result.Width > 0 && result.Height > 0
            && (info.Value.Width != result.Width || info.Value.Height != result.Height))
            return result with
            {
                SuggestedValue = null,
                Confidence = null,
                Counters = [new("", null, null, "Rotate the photo upright and upload it again, or enter the meter and reading manually.")]
            };
        using var image = SKBitmap.Decode(bytes);
        if (image is null)
            return result with
            {
                SuggestedValue = null,
                Confidence = null,
                Counters = [new("", null, null, "The image cannot be decoded. Upload a valid JPEG or PNG photo.")]
            };
        var values = new List<(CounterWindow Window, decimal? Value, decimal? Confidence)>();
        foreach (var window in windows)
        {
            ct.ThrowIfCancellationRequested();
            var rect = Clip(window.Box, image.Width, image.Height);
            if (rect.Width < 20 || rect.Height < 8)
            {
                values.Add((window, null, null));
                continue;
            }
            var red = RedWheel(image, rect);
            if (red is null)
            {
                // Preserve explicit decimal readings when the photo gives no evidence of a red wheel.
                if (!window.Words.Any(word => word.Text.Contains('.')))
                    values.Add((window, null, null));
                continue;
            }
            var words = window.Words;
            var last = words.Last();
            var reachesRed = last.Box!.Right >= red.Right - red.Width * .65;
            if (reachesRed && words.All(w => w.Confidence >= .60m))
            {
                var whole = RoundCounter(string.Concat(words.Select(w => w.Text)));
                values.Add((window, whole, whole is null ? null : words.Min(w => w.Confidence)));
                continue;
            }
            var prefixWords = words.Where(w => w.Box!.Right < red.Right - red.Width * .65).ToList();
            string? prefix = prefixWords.Count > 0 && prefixWords.All(w => w.Confidence >= .60m)
                ? string.Concat(prefixWords.Select(w => w.Text)) : null;
            decimal? confidence = prefix is null ? null : prefixWords.Min(w => w.Confidence);
            if (prefix is null)
            {
                using var enhanced = CounterCrop(image, rect);
                var crop = await readCrop(await Png(enhanced, ct), ct);
                var redStart = (red.X - rect.X) * 3 + 45;
                var prefixResult = (crop.Lines ?? []).SelectMany(l => l.Words)
                    .Where(w => w.Box is not null && w.Box.CenterX < redStart && Digits.IsMatch(w.Text))
                    .OrderBy(w => w.Box!.X).ToList();
                if (prefixResult.Count > 0 && prefixResult.All(w => w.Confidence >= .60m))
                {
                    var recovered = string.Concat(prefixResult.Select(w => w.Text));
                    // A focused pass may omit a leading wheel; never accept a shortened prefix.
                    if (recovered.Length == string.Concat(prefixWords.Select(w => w.Text)).Length)
                    {
                        prefix = recovered;
                        confidence = prefixResult.Min(w => w.Confidence);
                    }
                }
            }
            var redRect = new Rectangle(Math.Max(rect.X, rect.Right - (int)Math.Round(rect.Height * 1.15)),
                rect.Y, Math.Min(rect.Width, (int)Math.Round(rect.Height * 1.15)), rect.Height);
            using var redImage = RedCrop(image, redRect, true);
            var redResult = await readCrop(await Png(redImage, ct), ct);
            var digit = SingleDigit(redResult);
            if (digit is null)
            {
                using var colour = RedCrop(image, redRect, false);
                digit = SingleDigit(await readCrop(await Png(colour, ct), ct));
            }
            if (digit is null)
            {
                using var full = CounterCrop(image, rect);
                var fullResult = await readCrop(await Png(full, ct), ct);
                var redStart = (red.X - rect.X) * 3 + 45;
                var redWords = (fullResult.Lines ?? []).SelectMany(l => l.Words)
                    .Where(w => w.Box is not null && w.Box.CenterX >= redStart
                        && w.Text.Length == 1 && char.IsAsciiDigit(w.Text[0]) && w.Confidence >= .60m).ToList();
                if (redWords.Count == 1)
                    digit = redWords[0];
            }
            var value = prefix is not null && digit is not null && prefix.TrimEnd('.').Length is >= 4 and <= 10
                ? RoundCounter(prefix + digit.Text)
                : null;
            if (value is not null && digit is not null)
                confidence = Math.Min(confidence ?? 0, digit.Confidence);
            values.Add((window, value, value is null ? null : confidence));
        }
        if (values.Count == 0)
            return result;
        var serials = FindSerials(result);
        var counters = new List<MeterCounterCandidate>();
        foreach (var entry in values)
        {
            var associated = serials.Where(s => ClosestWindow(s.Box, windows) == entry.Window).ToList();
            if (associated.Count == 1)
                counters.Add(new(associated[0].Number, entry.Value, entry.Confidence, entry.Value is null ? Unclear : Review));
            else
                counters.Add(new("", null, null, "The counter could not be paired with one complete NO. label. Upload one meter at a time."));
        }
        return result with
        {
            SuggestedValue = counters.Count == 1 ? counters[0].Value : null,
            Confidence = counters.Count == 1 ? counters[0].Confidence : null,
            Counters = counters,
            Status = counters.Count == 1 ? counters[0].Status : "Multiple counters are visible. Select the exact meter number before recording a reading."
        };
    }

    private static MeterOcrBox Union(IReadOnlyList<MeterOcrBox> boxes) => new(boxes.Min(b => b.X), boxes.Min(b => b.Y),
        boxes.Max(b => b.Right) - boxes.Min(b => b.X), boxes.Max(b => b.Bottom) - boxes.Min(b => b.Y));
    private static Rectangle Clip(MeterOcrBox box, int width, int height)
    {
        var x = Math.Clamp((int)box.X, 0, width - 1);
        var y = Math.Clamp((int)box.Y, 0, height - 1);
        return new(x, y, Math.Max(0, Math.Min((int)box.Right, width) - x), Math.Max(0, Math.Min((int)box.Bottom, height) - y));
    }
    private static MeterOcrBox? RedWheel(SKBitmap image, Rectangle rect)
    {
        var xs = new List<int>();
        var ys = new List<int>();
        for (var y = rect.Top; y < rect.Bottom; y++)
            for (var x = rect.Left + rect.Width / 2; x < rect.Right; x++)
            {
                var p = image.GetPixel(x, y);
                if (p.Red > 55 && p.Red > p.Green * 1.3 && p.Red > p.Blue * 1.3 && p.Red - p.Green > 25)
                {
                    xs.Add(x);
                    ys.Add(y);
                }
            }
        if (xs.Count < rect.Width * rect.Height * .02)
            return null;
        var box = new MeterOcrBox(xs.Min(), ys.Min(), xs.Max() - xs.Min() + 1, ys.Max() - ys.Min() + 1);
        return box.Width >= rect.Height * .35 && box.CenterX > rect.X + rect.Width * .7 ? box : null;
    }
    private static decimal? RoundCounter(string text)
    {
        if (!CounterText.IsMatch(text) || !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return null;

        var kwh = text.Contains('.') ? value : value / 10m;
        return decimal.Round(kwh, 0, MidpointRounding.AwayFromZero);
    }
    private static MeterOcrWord? SingleDigit(MeterOcrResult result)
    {
        var words = (result.Lines ?? []).SelectMany(l => l.Words).Where(w => w.Text.Length == 1
            && char.IsAsciiDigit(w.Text[0]) && w.Confidence >= .60m).ToList();
        return words.Count == 1 ? words[0] : null;
    }
    private static List<(string Number, MeterOcrBox Box)> FindSerials(MeterOcrResult result)
    {
        var found = new List<(string, MeterOcrBox)>();
        var lines = result.Lines ?? [];
        foreach (var line in lines.Where(l => l.Box is not null))
        {
            var match = Serial.Match(line.Text);
            if (match.Success && !AtEdge(line.Box!, result.Width))
                found.Add((Regex.Replace(match.Groups["number"].Value, @"[\s-]", ""), line.Box!));
            else if (Label.IsMatch(line.Text))
            {
                var nearby = lines.Where(l => l.Box is not null && Digits.IsMatch(l.Text.Replace(" ", ""))
                    && l.Box.X >= line.Box!.Right && l.Box.X - line.Box.Right < line.Box.Height * 4
                    && Math.Abs(l.Box.CenterY - line.Box.CenterY) < line.Box.Height
                    && !AtEdge(l.Box, result.Width)).OrderBy(l => l.Box!.X).ToList();
                if (nearby.Count == 1)
                    found.Add((nearby[0].Text.Replace(" ", ""), nearby[0].Box!));
            }
        }
        return found.DistinctBy(s => (s.Item1, s.Item2)).ToList();
    }
    private static bool AtEdge(MeterOcrBox box, int width) => box.X < 3 || width > 0 && box.Right > width - 3;
    private static CounterWindow? ClosestWindow(MeterOcrBox serial, IReadOnlyList<CounterWindow> windows)
    {
        var ranked = windows.Where(w => serial.CenterY > w.Box.CenterY && serial.Y - w.Box.Bottom < w.Box.Height * 6
            && serial.X <= w.Box.Right && serial.Right >= w.Box.X
            && Math.Abs(serial.CenterX - w.Box.CenterX) < w.Box.Width)
            .Select(w => (Window: w, Score: (serial.Y - w.Box.Bottom) / w.Box.Height
                + Math.Abs(serial.CenterX - w.Box.CenterX) / w.Box.Width * 2)).OrderBy(x => x.Score).ToList();
        return ranked.Count == 0 || ranked.Count > 1 && ranked[1].Score - ranked[0].Score < .4 ? null : ranked[0].Window;
    }


    private static SKBitmap Crop(SKBitmap source, Rectangle rect)
    {
        var crop = new SKBitmap(rect.Width, rect.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        for (var y = 0; y < rect.Height; y++)
        for (var x = 0; x < rect.Width; x++)
            crop.SetPixel(x, y, source.GetPixel(rect.X + x, rect.Y + y));
        return crop;
    }
    private static SKBitmap CounterCrop(SKBitmap source, Rectangle rect)
    {
        using var crop = Crop(source, rect);
        for (var y = 0; y < crop.Height; y++)
        for (var x = 0; x < crop.Width; x++)
        {
            var p = crop.GetPixel(x, y);
            var red = p.Red > 55 && p.Red > p.Green * 1.3 && p.Red > p.Blue * 1.3 && p.Red - p.Green > 25;
            var v = red ? (byte)0 : (byte)(p.Red * .2126 + p.Green * .7152 + p.Blue * .0722);
            crop.SetPixel(x, y, new(v, v, v));
        }
        Normalize(crop, false);
        for (var y = 0; y < crop.Height; y++)
        for (var x = 0; x < crop.Width; x++)
        {
            var v = (byte)(255 - crop.GetPixel(x, y).Red);
            crop.SetPixel(x, y, new(v, v, v));
        }
        return Enlarge(crop, 3, 45);
    }
    private static SKBitmap RedCrop(SKBitmap source, Rectangle rect, bool green)
    {
        using var crop = Crop(source, rect);
        if (green)
        {
            Normalize(crop, true);
            for (var y = 0; y < crop.Height; y++)
            for (var x = 0; x < crop.Width; x++)
            {
                var v = crop.GetPixel(x, y).Green >= 120 ? (byte)0 : (byte)255;
                crop.SetPixel(x, y, new(v, v, v));
            }
        }
        return Enlarge(crop, 5, 70);
    }
    private static SKBitmap Enlarge(SKBitmap crop, int scale, int border)
    {
        using var scaled = new SKBitmap(crop.Width * scale, crop.Height * scale, SKColorType.Rgba8888, SKAlphaType.Opaque);
        if (!crop.ScalePixels(scaled, new SKSamplingOptions(SKCubicResampler.CatmullRom)))
            throw new InvalidOperationException("Unable to enlarge meter counter.");
        var padded = new SKBitmap(scaled.Width + border * 2, scaled.Height + border * 2, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(padded);
        canvas.Clear(SKColors.White);
        canvas.DrawBitmap(scaled, border, border, new SKSamplingOptions(SKFilterMode.Nearest));
        return padded;
    }
    private static void Normalize(SKBitmap image, bool green)
    {
        // Percentile stretching prevents one reflected highlight from suppressing a faint counter digit.
        var histogram = new int[256];
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
            histogram[green ? image.GetPixel(x, y).Green : image.GetPixel(x, y).Red]++;
        var target = image.Width * image.Height / 100;
        var low = 0;
        var high = 255;
        var count = 0;
        while (low < 254 && count + histogram[low] <= target)
            count += histogram[low++];
        count = 0;
        while (high > low + 1 && count + histogram[high] <= target)
            count += histogram[high--];
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
        {
            var p = image.GetPixel(x, y);
            var v = (byte)Math.Clamp(((green ? p.Green : p.Red) - low) * 255 / Math.Max(1, high - low), 0, 255);
            image.SetPixel(x, y, new(v, v, v));
        }
    }
    private static Task<byte[]> Png(SKBitmap image, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return Task.FromResult(data.ToArray());
    }
}
