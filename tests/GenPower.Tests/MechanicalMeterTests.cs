using GenPower.Admin.Integrations;
using SkiaSharp;
using System.Text.Json;

namespace GenPower.Tests;

public sealed class MechanicalMeterTests
{
    private static MeterOcrLine Line(string text, double x, double y, double width, double height,
        params MeterOcrWord[] words) => new(text, words.Length == 0 ? [new(text, .98m, new(x, y, width, height))] : words, new(x, y, width, height));
    private static MeterOcrResult Photo(bool split = false, bool missingRed = false, bool splitSerial = false, string digits = "012345")
    {
        var text = missingRed ? digits[..^1] : digits;
        var words = split ? text.Select((c, i) => new MeterOcrWord(c.ToString(), .98m, new(50 + i * 50, 100, 45, 60))).ToArray()
            : new[] { new MeterOcrWord(text, .98m, new(50, 100, missingRed ? 240 : 295, 60)) };
        var lines = new List<MeterOcrLine> { Line(split ? string.Join(" ", words.Select(w => w.Text)) : text, 50, 100, 295, 60, words),
            Line("kWh", 360, 105, 60, 40), Line("10000 1000 100 10 1 0.1", 50, 170, 295, 20) };
        if (splitSerial)
        {
            lines.Add(Line("NO:", 50, 215, 30, 20));
            lines.Add(Line("98765001", 90, 210, 150, 25));
        }
        else
            lines.Add(Line("No.98765001", 50, 210, 190, 25));
        return new(null, null, "", lines, 800, 400);
    }
    private static byte[] Image(bool second = false, bool redWheel = true)
    {
        using var bitmap = new SKBitmap(second ? 1000 : 800, 400);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Black };
        canvas.DrawRect(45, 95, 310, 70, paint);
        if (redWheel)
        {
            paint.Color = SKColors.Red;
            canvas.DrawRect(300, 100, 50, 60, paint);
        }
        if (second)
        {
            paint.Color = SKColors.Black;
            canvas.DrawRect(445, 95, 310, 70, paint);
            paint.Color = SKColors.Red;
            canvas.DrawRect(700, 100, 50, 60, paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
    [Theory]
    [InlineData("199914", false, false, 19991)]
    [InlineData("199915", true, false, 19992)]
    [InlineData("012345", true, true, 1235)]
    [InlineData("195953", false, false, 19595)]
    [InlineData("19991.4", false, false, 19991)]
    [InlineData("19991.5", false, false, 19992)]
    public async Task The_red_digit_is_tenths_and_scale_weights_are_ignored(string digits, bool split, bool splitSerial, int expected)
    {
        var result = await MechanicalMeterReader.EnhanceAsync(Image(), Photo(split, splitSerial: splitSerial, digits: digits),
            (_, _) => throw new InvalidOperationException("Clear digits need no extra OCR request."), default);
        var meter = MeterImageAnalyzer.Analyze(result, [new("m", "98765001")]);
        Assert.Equal("m", meter.MeterId);
        Assert.Equal((decimal)expected, meter.Value);
    }

    [Fact]
    public async Task An_explicit_decimal_reading_without_a_red_wheel_keeps_its_fraction()
    {
        var result = await MechanicalMeterReader.EnhanceAsync(Image(redWheel: false), Photo(digits: "19991.4"),
            (_, _) => throw new InvalidOperationException("A digital display needs no extra OCR request."), default);
        var meter = MeterImageAnalyzer.Analyze(result, [new("m", "98765001")]);
        Assert.Equal(19991.4m, meter.Value);
    }

    [Theory]
    [InlineData("4", 1234)]
    [InlineData("5", 1235)]
    public async Task A_missing_red_digit_is_recovered_and_rounded_from_its_own_crop(string digit, int expected)
    {
        var calls = 0;
        var result = await MechanicalMeterReader.EnhanceAsync(Image(), Photo(missingRed: true), (_, _) =>
        {
            calls++;
            return Task.FromResult(new MeterOcrResult(null, null, "", [Line(digit, 10, 10, 50, 70)]));
        }, default);
        Assert.Equal((decimal)expected, Assert.Single(result.Counters!).Value);
        Assert.Equal(1, calls);
    }
    [Fact]
    public async Task A_low_confidence_red_digit_is_not_guessed_or_silently_dropped()
    {
        var result = await MechanicalMeterReader.EnhanceAsync(Image(), Photo(missingRed: true), (_, _) =>
            Task.FromResult(new MeterOcrResult(null, null, "", [Line("6", 10, 10, 50, 70, new MeterOcrWord("6", .207m, new(10, 10, 50, 70)))])), default);
        var candidate = Assert.Single(result.Counters!);
        Assert.Null(candidate.Value);
        Assert.Contains("unclear", candidate.Status);
    }
    [Fact]
    public void A_second_owners_meter_cannot_change_the_matched_meters_reading()
    {
        var result = new MeterOcrResult(null, null, "", Counters: [new("98765001", 12345, .98m, "review"), new("98765002", 67890, .98m, "review")]);
        var analysis = MeterImageAnalyzer.Analyze(result, [new("own", "98765001")]);
        Assert.Equal("own", analysis.MeterId);
        Assert.Equal(12345m, analysis.Value);
        Assert.True(MeterImageAnalyzer.Analyze(result, [new("one", "98765001"), new("two", "98765002")]).AmbiguousMeter);
    }
    [Fact]
    public async Task Clipped_serials_near_the_image_edge_cannot_identify_a_meter()
    {
        var photo = Photo();
        var lines = photo.Lines!.Take(3).Append(Line("No.1", 780, 210, 20, 25)).ToList();
        var result = await MechanicalMeterReader.EnhanceAsync(Image(), photo with
        {
            Lines = lines
        }, (_, _) => throw new InvalidOperationException(), default);
        Assert.Null(MeterImageAnalyzer.Analyze(result, [new("wrong", "1")]).MeterId);
    }
    [Fact]
    public async Task Two_counters_pair_with_their_own_NO_labels_in_one_photo()
    {
        var photo = Photo();
        var lines = photo.Lines!.Concat(new[]
        {
            Line("067890", 450, 100, 295, 60), Line("kWh", 760, 105, 60, 40),
            Line("NO:98765002", 450, 210, 190, 25)
        }).ToList();
        var result = await MechanicalMeterReader.EnhanceAsync(Image(true), photo with
        {
            Lines = lines,
            Width = 1000
        },
            (_, _) => throw new InvalidOperationException("Clear counters need no extra call."), default);
        Assert.Equal(2, result.Counters!.Count);
        Assert.Equal(1235m, result.Counters.Single(c => c.MeterNumber == "98765001").Value);
        Assert.Equal(6789m, result.Counters.Single(c => c.MeterNumber == "98765002").Value);
        Assert.Null(result.SuggestedValue);
    }

    [Fact]
    public void Azure_geometry_and_confidences_are_preserved()
    {
        using var json = JsonDocument.Parse("""{"metadata":{"width":800,"height":400},"readResult":{"blocks":[{"lines":[{"text":"012345","boundingPolygon":[{"x":50,"y":100},{"x":345,"y":100},{"x":345,"y":160},{"x":50,"y":160}],"words":[{"text":"012345","confidence":0.98,"boundingPolygon":[{"x":50,"y":100},{"x":345,"y":100},{"x":345,"y":160},{"x":50,"y":160}]}]}]}]}}""");
        var result = AzureMeterOcrService.Parse(json.RootElement);
        Assert.Equal(800, result.Width);
        Assert.Equal(400, result.Height);
        Assert.Equal(295, result.Lines![0].Words[0].Box!.Width);
        Assert.Equal(.98m, result.Lines[0].Words[0].Confidence);
    }
}
