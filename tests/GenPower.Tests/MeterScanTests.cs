using GenPower.Admin.Integrations;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using System.Text.Json;

namespace GenPower.Tests;

public sealed class MeterScanTests
{
    internal static MeterOcrResult Read(params string[] lines)
    {
        var payload = JsonSerializer.Serialize(new
        {
            readResult = new
            {
                blocks = new[] { new { lines = lines.Select(text => new
        {
            text,
            words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => new { text = word, confidence = .98m })
        }) } }
            }
        });
        using var document = JsonDocument.Parse(payload);
        return AzureMeterOcrService.Parse(document.RootElement);
    }

    [Fact]
    public void Image_identifies_meter_and_reads_display_without_using_electrical_ratings()
    {
        var result = MeterImageAnalyzer.Analyze(Read("Meter number GP-MTR-1001", "001100.5 kWh", "230 V 50 Hz 5(60) A"), [new("one", "GP-MTR-1001")]);
        Assert.Equal("one", result.MeterId);
        Assert.Equal(1100.5m, result.Value);
    }

    [Theory]
    [InlineData("Serial number:")]
    [InlineData("No.")]
    [InlineData("N°")]
    public void Numeric_serial_is_not_a_kwh_reading(string label)
    {
        var result = MeterImageAnalyzer.Analyze(Read(label + " 987654", "001100.5 kWh"), [new("one", "987654")]);
        Assert.Equal("one", result.MeterId);
        Assert.Equal(1100.5m, result.Value);
    }

    [Fact]
    public void Unlabelled_consumption_cannot_identify_a_numeric_meter()
    {
        var result = MeterImageAnalyzer.Analyze(Read("123456 kWh"), [new("one", "123456")]);
        Assert.Null(result.MeterId);
        Assert.Null(result.UnassignedMeterNumbers);
    }

    [Fact]
    public void Meter_match_uses_the_entire_number()
    {
        var result = MeterImageAnalyzer.Analyze(Read("Meter number MT-1234", "1100 kWh"), [new("one", "MT-123")]);
        Assert.Null(result.MeterId);
    }

    [Fact]
    public void Spacing_and_separator_variations_match_a_single_registered_meter()
    {
        var result = MeterImageAnalyzer.Analyze(Read("GP MTR 1001", "1100 kWh"), [new("one", "GP-MTR-1001")]);
        Assert.Equal("one", result.MeterId);
        Assert.Equal(1100m, result.Value);
    }

    [Fact]
    public void Normalized_collisions_require_explicit_identification()
    {
        var result = MeterImageAnalyzer.Analyze(Read("GP-12", "1100 kWh"), [new("one", "GP-12"), new("two", "GP12")]);
        Assert.True(result.AmbiguousMeter);
        Assert.Null(result.MeterId);
        Assert.Null(result.Value);
    }

    [Fact]
    public void Photo_with_two_registered_meters_never_selects_a_resident()
    {
        var result = MeterImageAnalyzer.Analyze(Read("MT-42 MT-99", "1100 kWh"), [new("one", "MT-42"), new("two", "MT-99")]);
        Assert.Null(result.MeterId);
        Assert.True(result.AmbiguousMeter);
    }

    [Fact]
    public void Ambiguous_numeric_readings_are_not_ranked_into_a_billable_value()
    {
        var result = Read("1100 98765");
        Assert.Null(result.SuggestedValue);
        Assert.Contains("Multiple numbers", result.Status);
    }

    [Theory]
    [InlineData("12,847 kWh")]
    [InlineData("230 V")]
    [InlineData("50 Hz")]
    [InlineData("Model 1100")]
    public void Ambiguous_separator_or_nameplate_metadata_requires_manual_reading(string text)
        => Assert.Null(Read(text).SuggestedValue);

    [Fact]
    public void Low_confidence_digits_require_manual_entry()
    {
        var lines = new[] { new MeterOcrLine("1100 kWh", [new("1100", .4m), new("kWh", .99m)]) };
        Assert.Null(MeterImageAnalyzer.SuggestReading(lines).SuggestedValue);
    }

    [Fact]
    public async Task Photo_flow_loads_assigned_resident_and_database_previous_reading()
    {
        using var fixture = new ScanFixture(Read("MT-42", "1100.5 kWh"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        Assert.Equal("Rami Haddad", preview.Subscription!.Customer.FullName);
        Assert.Equal(1000m, preview.Subscription.Meter!.LastReading);
        Assert.Equal(1100.5m, preview.Value);
        Assert.Equal("Photo", preview.MatchMethod);
        var resolved = await fixture.Service.ResolveAsync(preview.Token, "collector-a", default);
        Assert.Equal("subscription-a", resolved.Subscription.Id);
        Assert.True(File.Exists(fixture.Service.PhotoPath(preview.Token, "collector-a")));
    }

    [Fact]
    public async Task Unreadable_identity_loads_no_resident_until_exact_meter_number_is_entered()
    {
        using var fixture = new ScanFixture(new(null, null, "OCR not configured."));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        Assert.Null(preview.Subscription);
        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Service.ResolveAsync(preview.Token, "collector-a", default));
        var identified = await fixture.Service.IdentifyAsync(preview.Token, "MT-42", "collector-a", default);
        Assert.Equal("Rami Haddad", identified.Subscription!.Customer.FullName);
        Assert.Equal(1000m, identified.Subscription.Meter!.LastReading);
        Assert.Null(identified.Value);
        Assert.Equal("EnteredMeterNumber", identified.MatchMethod);
        Assert.Equal("subscription-a", (await fixture.Service.ResolveAsync(identified.Token, "collector-a", default)).Subscription.Id);
    }

    [Fact]
    public async Task Unknown_meter_cannot_be_used_to_save_a_reading()
    {
        using var fixture = new ScanFixture(Read("MT-UNKNOWN", "1100 kWh"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        Assert.Null(preview.Subscription);
        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Service.IdentifyAsync(preview.Token, "MT-UNKNOWN", "collector-a", default));
    }

    [Theory]
    [InlineData("No.98765011", "98765011")]
    [InlineData("Meter number: MT-98765011", "MT-98765011")]
    public async Task Readable_unassigned_serial_survives_review_without_a_billable_value(string line, string serial)
    {
        using var fixture = new ScanFixture(Read(line, "1100 kWh"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        Assert.Null(preview.Subscription);
        Assert.Null(preview.SuggestedValue);
        Assert.Equal(serial, Assert.Single(preview.UnassignedMeterNumbers));
        var restored = await fixture.Service.PreviewAsync(preview.Token, "collector-a", default);
        Assert.Equal(serial, Assert.Single(restored.UnassignedMeterNumbers));
        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Service.ResolveAsync(preview.Token, "collector-a", default));
    }

    [Fact]
    public void Assigned_serial_without_a_paired_counter_does_not_show_a_missing_assignment()
    {
        var result = Read("No.98765011") with { Counters = [new("", null, null, "Unpaired counter")] };
        var analysis = MeterImageAnalyzer.Analyze(result, [new("one", "98765011")]);
        Assert.Null(analysis.MeterId);
        Assert.Null(analysis.UnassignedMeterNumbers);
    }

    [Fact]
    public async Task Another_collector_cannot_use_or_view_the_uploaded_photo_receipt()
    {
        using var fixture = new ScanFixture(Read("MT-42", "1100 kWh"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Service.PreviewAsync(preview.Token, "collector-b", default));
        Assert.Throws<BusinessRuleException>(() => fixture.Service.PhotoPath(preview.Token, "collector-b"));
    }

    [Fact]
    public async Task Modified_receipt_is_rejected()
    {
        using var fixture = new ScanFixture(Read("MT-42", "1100 kWh"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        var chars = preview.Token.ToCharArray();
        chars[chars.Length / 2] = chars[chars.Length / 2] == 'A' ? 'B' : 'A';
        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Service.ResolveAsync(new string(chars), "collector-a", default));
    }

    [Fact]
    public async Task Meter_assignment_is_rechecked_before_saving()
    {
        using var fixture = new ScanFixture(Read("MT-42", "1100 kWh"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        fixture.Repository.Subscriptions.Clear();
        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Service.ResolveAsync(preview.Token, "collector-a", default));
    }

    [Fact]
    public async Task Identified_photo_cannot_be_switched_to_a_different_meter()
    {
        using var fixture = new ScanFixture(Read("MT-42", "1100 kWh"));
        fixture.Repository.Subscriptions.Add(ScanFixture.Subscription("subscription-b", "meter-b", "MT-99"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Service.IdentifyAsync(preview.Token, "MT-99", "collector-a", default));
    }

    [Fact]
    public async Task Fixed_subscriptions_are_excluded_from_photo_identification()
    {
        using var fixture = new ScanFixture(Read("MT-42", "1100 kWh"));
        fixture.Repository.Subscriptions[0].BillingType = "Fixed";
        Assert.Null((await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default)).Subscription);
    }

    [Fact]
    public async Task Exact_meter_selection_from_a_multi_meter_photo_loads_only_its_own_counter()
    {
        using var fixture = new ScanFixture(new(null, null, "", Counters:
            [new("MT-42", 12345, .98m, "Review"), new("MT-99", 67890, .98m, "Review")]));
        fixture.Repository.Subscriptions.Add(ScanFixture.Subscription("subscription-b", "meter-b", "MT-99"));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        Assert.Null(preview.Subscription);
        Assert.Null(preview.Value);
        var selected = await fixture.Service.IdentifyAsync(preview.Token, "MT-99", "collector-a", default);
        Assert.Equal("subscription-b", selected.Subscription!.Id);
        Assert.Equal(67890m, selected.Value);
        Assert.Equal(1000m, selected.Subscription.Meter!.LastReading);
    }

    [Fact]
    public async Task An_unseen_meter_never_inherits_another_photographed_meters_counter()
    {
        using var fixture = new ScanFixture(new(null, null, "", Counters: [new("not-assigned", 12345, .98m, "Review")]));
        var preview = await fixture.Service.ScanAsync(ScanFixture.Photo(), DateTime.UtcNow.ToString("yyyy-MM"), "collector-a", default);
        Assert.Equal("not-assigned", Assert.Single(preview.UnassignedMeterNumbers));
        var selected = await fixture.Service.IdentifyAsync(preview.Token, "MT-42", "collector-a", default);
        Assert.Null(selected.Value);
        Assert.Empty(selected.UnassignedMeterNumbers);
    }

    private sealed class ScanFixture : IDisposable
    {
        private readonly string directory = Directory.CreateTempSubdirectory("GenPowerScan-").FullName;
        public StubRepository Repository { get; } = new();
        public MeterScanService Service
        {
            get;
        }
        public ScanFixture(MeterOcrResult result)
        {
            Repository.Subscriptions.Add(Subscription("subscription-a", "meter-a", "MT-42"));
            Service = new(Repository, new MeterPhotoStorage(new TestEnvironment { ContentRootPath = directory }),
                new StubOcr(result), new EphemeralDataProtectionProvider());
        }
        public static Subscription Subscription(string id, string meterId, string number) => new()
        {
            Id = id,
            CustomerId = "resident-a",
            BillingType = "Metered",
            Status = "Active",
            Customer = new()
            {
                Id = "resident-a",
                FullName = "Rami Haddad",
                Email = "rami@example.test"
            },
            Generator = new()
            {
                Name = "Hamra"
            },
            Plan = new()
            {
                Name = "Metered 5A"
            },
            Meter = new()
            {
                Id = meterId,
                SubscriptionId = id,
                MeterNumber = number,
                InitialReading = 1000,
                LastReading = 1000
            }
        };
        public static IFormFile Photo()
        {
            var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
            return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Photo", "meter.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
        }
        public void Dispose()
        {
            var full = Path.GetFullPath(directory);
            if (!full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected temporary directory.");
            Directory.Delete(full, recursive: true);
        }
    }

    private sealed class StubOcr(MeterOcrResult result) : IMeterOcrService
    {
        public Task<MeterOcrResult> ReadAsync(byte[] image, string contentType, CancellationToken ct) => Task.FromResult(result);
    }
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "GenPower.Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class StubRepository : IAdminRepository
    {
        public List<Subscription> Subscriptions { get; } = [];
        public IQueryable<Subscription> SubscriptionRecords() => Subscriptions.AsQueryable();
        public IQueryable<PlanChangeRequest> RequestRecords() => throw new NotSupportedException();
        public IQueryable<MeterReading> ReadingRecords() => throw new NotSupportedException();
        public IQueryable<Invoice> InvoiceRecords() => throw new NotSupportedException();
        public Task<List<Subscription>> SubscriptionsAsync(CancellationToken ct = default) => Task.FromResult(Subscriptions);
        public Task<Subscription?> SubscriptionAsync(string id, CancellationToken ct = default) => Task.FromResult(Subscriptions.SingleOrDefault(x => x.Id == id));
        public Task<List<Generator>> GeneratorsAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<Plan>> PlansAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<Customer>> CustomersAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<PlanChangeRequest>> RequestsAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<MeterReading>> ReadingsAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<Invoice>> InvoicesAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Generator> LockGeneratorAsync(string id, CancellationToken ct) => throw new NotSupportedException();
        public Task<Subscription> LockSubscriptionAsync(string id, CancellationToken ct) => throw new NotSupportedException();
        public Task<Meter> LockMeterAsync(string id, CancellationToken ct) => throw new NotSupportedException();
        public Task SaveAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
}
