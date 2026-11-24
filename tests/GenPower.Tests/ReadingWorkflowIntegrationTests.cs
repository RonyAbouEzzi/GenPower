using GenPower.Admin.Data;
using GenPower.Admin.Integrations;
using GenPower.Admin.Messaging;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using GenPower.Client.Data;
using GenPower.Client.Messaging;
using GenPower.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using System.Text.Json;

namespace GenPower.Tests;

public sealed class RequiresReadingDatabasesAttribute : FactAttribute
{
    public RequiresReadingDatabasesAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB"))
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")))
            Skip = "Set GENPOWER_TEST_ADMIN_DB and GENPOWER_TEST_CLIENT_DB to isolated initialized databases.";
    }
}

public sealed class ReadingWorkflowIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Direct_confirmation_and_existing_reading_flows_publish_previous_and_new_kwh()
    {
        await using var admin = new AdminDbContext(new DbContextOptionsBuilder<AdminDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!).Options);
        await using var client = new ClientDbContext(new DbContextOptionsBuilder<ClientDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")!).Options);
        var id = Guid.NewGuid().ToString();
        var actor = "scan-test-" + id;
        var directory = Directory.CreateTempSubdirectory("GenPowerScanIntegration-").FullName;
        var subscription = new Subscription
        {
            Id = id, CustomerId = id, GeneratorId = id, PlanId = id, BillingType = "Metered", Status = "Active", Amps = 5, Version = 1,
            Customer = new() { Id = id, Email = id + "@example.test", FullName = "Photo workflow resident", Phone = "70000000", Address = "Beirut", Version = 1 },
            Generator = new() { Id = id, Name = "Scan integration", Location = "Beirut", CapacityAmps = 10, AllocatedAmps = 5, IsActive = true, Version = 1 },
            Plan = new() { Id = id, Name = "Scan metered", Amps = 5, BillingType = "Metered", PricePerKwh = .35m, IsActive = true },
            Meter = new() { Id = id, SubscriptionId = id, MeterNumber = "SCAN-" + id, InitialReading = 1000, LastReading = 1000, Version = 1 }
        };
        try
        {
            admin.Subscriptions.Add(subscription);
            await admin.SaveChangesAsync();
            var repo = new AdminRepository(admin);
            var photos = new MeterPhotoStorage(new TestEnvironment { ContentRootPath = directory });
            var ocr = new StubOcr(MeterScanTests.Read("Meter number " + subscription.Meter.MeterNumber, "001100 kWh", "230 V 50 Hz"));
            var scans = new MeterScanService(repo, photos, ocr, new EphemeralDataProtectionProvider());
            var service = new MeterReadingService(admin, repo, new GenPower.Admin.Messaging.OutboxWriter(admin), photos, ocr);
            var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
            var photo = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Photo", "meter.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
            var directPeriod = DateTime.UtcNow.AddMonths(-2).ToString("yyyy-MM");
            var directPreview = await scans.ScanAsync(photo, directPeriod, actor, default);
            var directReceipt = await scans.ResolveAsync(directPreview.Token, actor, default);
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.ConfirmPhotoAsync(directReceipt, 999m, actor, default));
            Assert.Null(await service.ExistingScanStatusAsync(subscription.Meter!.Id, directPeriod, default));

            var directReading = await service.ConfirmPhotoAsync(directReceipt, 1050m, actor, default);
            Assert.Equal(directReading, await service.ConfirmPhotoAsync(directReceipt, 1050m, actor, default));
            Assert.Equal("Confirmed", await service.ExistingScanStatusAsync(subscription.Meter.Id, directPeriod, default));
            Assert.True(File.Exists(photos.Resolve(directReceipt.FileName)));
            var duplicate = await scans.ScanAsync(photo, directPeriod, actor, default);
            var duplicateReceipt = await scans.ResolveAsync(duplicate.Token, actor, default);
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.ConfirmPhotoAsync(duplicateReceipt, 1100m, actor, default));

            var previousMonth = DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM");
            var preview = await scans.ScanAsync(photo, previousMonth, actor, default);
            Assert.Equal(subscription.CustomerId, preview.Subscription!.CustomerId);
            Assert.Equal(1050m, preview.Subscription.Meter!.LastReading);
            Assert.Equal(1100m, preview.Value);
            Assert.False(await admin.MeterReadings.AnyAsync(x => x.SubscriptionId == id && x.Period == previousMonth));

            var receipt = await scans.ResolveAsync(preview.Token, actor, default);
            var photoReading = await service.SavePhotoDraftAsync(new ReadingViewModel
                { SubscriptionId = id, Period = previousMonth, Value = preview.Value!.Value }, receipt, actor, false, default);
            Assert.Equal("Draft", (await admin.MeterReadings.FindAsync(photoReading))!.Status);
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.ConfirmAsync(photoReading, 1, actor, false, false, default));
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.ConfirmAsync(photoReading, 0, actor, false, true, default));
            await service.ConfirmAsync(photoReading, 1, actor, false, true, default);
            Assert.Equal(1100m, (await admin.Meters.FindAsync(id))!.LastReading);

            // The existing manual path still accepts a reading with no uploaded file.
            var manualReading = await service.SaveDraftAsync(new ReadingViewModel
                { SubscriptionId = id, Period = DateTime.UtcNow.ToString("yyyy-MM"), Value = 1150 }, actor, false, default);
            Assert.Null((await admin.MeterReadings.FindAsync(manualReading))!.PhotoFileName);
            subscription.Status = "Cancelled";
            await admin.SaveChangesAsync();
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.ConfirmAsync(manualReading, 1, actor, false, true, default));
            subscription.Status = "Active";
            await admin.SaveChangesAsync();
            await service.ConfirmAsync(manualReading, 1, actor, false, true, default);

            var envelopes = (await admin.OutboxMessages.Where(x => x.MessageType == nameof(MeterReadingPosted) && x.Payload.Contains(id)).ToListAsync())
                .Select(x => JsonSerializer.Deserialize<MessageEnvelope>(x.Payload, MessageEnvelope.Json)!).ToList();
            Assert.Equal(3, envelopes.Count);
            foreach (var envelope in envelopes) await new ClientMessageHandler(client).HandleAsync(envelope, default);
            await client.SaveChangesAsync();
            var residentDirect = await client.MeterReadingCopies.SingleAsync(x => x.Id == directReading);
            Assert.Equal(1000m, residentDirect.PreviousValue);
            Assert.Equal(1050m, residentDirect.Value);
            var residentPhoto = await client.MeterReadingCopies.SingleAsync(x => x.Id == photoReading);
            Assert.Equal(subscription.CustomerId, residentPhoto.CustomerId);
            Assert.Equal(subscription.Meter.MeterNumber, residentPhoto.MeterNumber);
            Assert.Equal(1050m, residentPhoto.PreviousValue);
            Assert.Equal(1100m, residentPhoto.Value);
            var residentManual = await client.MeterReadingCopies.SingleAsync(x => x.Id == manualReading);
            Assert.Equal(1100m, residentManual.PreviousValue);
            Assert.Equal(1150m, residentManual.Value);
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveDraftAsync(new ReadingViewModel
                { SubscriptionId = id, Period = DateTime.UtcNow.ToString("yyyy-MM"), Value = 1200 }, actor, false, default));
        }
        finally
        {
            var messages = await admin.OutboxMessages.Where(x => x.Payload.Contains(id)).Select(x => x.Id).ToListAsync();
            await client.MeterReadingCopies.Where(x => x.SubscriptionId == id).ExecuteDeleteAsync();
            await admin.MessageLogs.Where(x => messages.Contains(x.MessageId!)).ExecuteDeleteAsync();
            await admin.OutboxMessages.Where(x => messages.Contains(x.Id)).ExecuteDeleteAsync();
            await admin.AuditLogs.Where(x => x.Actor == actor).ExecuteDeleteAsync();
            await admin.MeterReadings.Where(x => x.SubscriptionId == id).ExecuteDeleteAsync();
            await admin.Meters.Where(x => x.SubscriptionId == id).ExecuteDeleteAsync();
            await admin.Subscriptions.Where(x => x.Id == id).ExecuteDeleteAsync();
            await admin.Customers.Where(x => x.Id == id).ExecuteDeleteAsync();
            await admin.Plans.Where(x => x.Id == id).ExecuteDeleteAsync();
            await admin.Generators.Where(x => x.Id == id).ExecuteDeleteAsync();
            if (!Path.GetFullPath(directory).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected temporary directory.");
            Directory.Delete(directory, recursive: true);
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
}
