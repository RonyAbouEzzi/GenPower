using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using GenPower.Admin.Integrations;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.DataProtection;

namespace GenPower.Admin.Services;

public sealed record ResolvedMeterScan(Subscription Subscription, string FileName,
    decimal? SuggestedValue, decimal? Confidence, string Status, string Period = "", bool Staged = false);

/// <summary>Photo-first identification, with an encrypted, expiring receipt tied to its collector.</summary>
public sealed class MeterScanService(IAdminRepository repo, MeterPhotoStorage photos, IMeterOcrService ocr,
    IDataProtectionProvider protection)
{
    // Older reviews can contain suggestions that treated the red tenths digit as whole kWh.
    private readonly ITimeLimitedDataProtector protector = protection.CreateProtector("GenPower.MeterScan.v2").ToTimeLimitedDataProtector();
    private sealed record ScanReceipt(string Actor, string FileName, string Period, string? MeterId,
        string? SubscriptionId, decimal? SuggestedValue, decimal? Confidence, string Status, string MatchMethod,
        IReadOnlyList<MeterCounterCandidate>? Counters = null, bool Staged = false, IReadOnlyList<string>? UnassignedMeterNumbers = null);

    public async Task<MeterScanReviewViewModel> ScanAsync(IFormFile photo, string period, string actor, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(period);
        var stored = await photos.StageAsync(photo, ct);
        var result = await ocr.ReadAsync(stored.Bytes, stored.ContentType, ct);
        var subscriptions = await ActiveSubscriptions(ct);
        var analysis = MeterImageAnalyzer.Analyze(result, subscriptions.Select(x => new MeterIdentity(x.Meter!.Id, x.Meter.MeterNumber)));
        var subscription = subscriptions.SingleOrDefault(x => x.Meter!.Id == analysis.MeterId);
        var receipt = new ScanReceipt(actor, stored.FileName, period, analysis.MeterId, subscription?.Id,
            analysis.Value, analysis.Confidence, analysis.Status, subscription is null ? "" : "Photo",
            result.Counters?.Where(c => c.MeterNumber.Length == 0 || subscriptions.Any(s =>
                MeterImageAnalyzer.NormalizeNumber(s.Meter!.MeterNumber) == MeterImageAnalyzer.NormalizeNumber(c.MeterNumber))).Take(4).ToList(),
            Staged: true, UnassignedMeterNumbers: analysis.UnassignedMeterNumbers);
        return BuildPreview(Protect(receipt), receipt, subscription);
    }

    public async Task<MeterScanReviewViewModel> IdentifyAsync(string token, string number, string actor, CancellationToken ct)
    {
        var receipt = Read(token, actor);
        var matches = (await ActiveSubscriptions(ct)).Where(x => string.Equals(x.Meter!.MeterNumber,
            number.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count != 1)
            throw new BusinessRuleException("No active meter assignment was found in your workspace for the number you entered.");
        var subscription = matches[0];
        if (receipt.MeterId is not null && (receipt.MeterId != subscription.Meter!.Id || receipt.SubscriptionId != subscription.Id))
            throw new BusinessRuleException("This photo was identified as a different meter. Start again with the correct photo.");
        if (receipt.Counters is not null)
        {
            var ownCounter = receipt.Counters.Where(c => MeterImageAnalyzer.NormalizeNumber(c.MeterNumber)
                == MeterImageAnalyzer.NormalizeNumber(subscription.Meter!.MeterNumber)).ToList();
            receipt = receipt with
            {
                SuggestedValue = ownCounter.Count == 1 ? ownCounter[0].Value : null,
                Confidence = ownCounter.Count == 1 ? ownCounter[0].Confidence : null
            };
        }
        var serialIsSuggestion = decimal.TryParse(subscription.Meter!.MeterNumber, NumberStyles.None,
            CultureInfo.InvariantCulture, out var serial) && serial == receipt.SuggestedValue;
        receipt = receipt with
        {
            MeterId = subscription.Meter.Id,
            SubscriptionId = subscription.Id,
            SuggestedValue = serialIsSuggestion ? null : receipt.SuggestedValue,
            Confidence = serialIsSuggestion ? null : receipt.Confidence,
            UnassignedMeterNumbers = null,
            MatchMethod = "EnteredMeterNumber",
            Status = serialIsSuggestion ? "The detected number is the meter serial. Enter the cumulative kWh value from the display."
                : receipt.SuggestedValue is null ? "Meter found by its exact number. Enter the new kWh value from the display; no reliable OCR reading is available."
                : "Meter found by its exact number. Verify the suggested new reading against the photo."
        };
        return BuildPreview(Protect(receipt), receipt, subscription);
    }

    public async Task<MeterScanReviewViewModel> PreviewAsync(string token, string actor, CancellationToken ct)
    {
        var receipt = Read(token, actor);
        return BuildPreview(token, receipt, await FindSubscription(receipt, ct));
    }

    public async Task<ResolvedMeterScan> ResolveAsync(string token, string actor, CancellationToken ct)
    {
        var receipt = Read(token, actor);
        var subscription = await FindSubscription(receipt, ct)
            ?? throw new BusinessRuleException("Identify the meter before saving a reading. A resident name is not required.");
        return new(subscription, receipt.FileName, receipt.SuggestedValue, receipt.Confidence, receipt.Status, receipt.Period, receipt.Staged);
    }

    public string PhotoPath(string token, string actor)
    {
        var receipt = Read(token, actor);
        return photos.Resolve(receipt.FileName, receipt.Staged);
    }

    private async Task<List<Subscription>> ActiveSubscriptions(CancellationToken ct) =>
        (await repo.SubscriptionsAsync(ct)).Where(x => x.BillingType == "Metered" && x.Status == "Active" && x.Meter is not null).ToList();

    private async Task<Subscription?> FindSubscription(ScanReceipt receipt, CancellationToken ct)
    {
        if (receipt.MeterId is null)
            return null;
        var subscription = (await ActiveSubscriptions(ct)).SingleOrDefault(x => x.Id == receipt.SubscriptionId && x.Meter!.Id == receipt.MeterId);
        return subscription ?? throw new BusinessRuleException("The meter assignment changed. Scan the photo again before recording a reading.");
    }

    private string Protect(ScanReceipt receipt) => protector.Protect(JsonSerializer.Serialize(receipt), TimeSpan.FromMinutes(20));

    private ScanReceipt Read(string token, string actor)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > 16000)
                throw new CryptographicException();
            var receipt = JsonSerializer.Deserialize<ScanReceipt>(protector.Unprotect(token, out _));
            if (receipt is null || receipt.Actor != actor || !File.Exists(photos.Resolve(receipt.FileName, receipt.Staged)))
                throw new CryptographicException();
            return receipt;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            throw new BusinessRuleException("This photo review has expired or is invalid. Upload the photo again.");
        }
    }

    private static MeterScanReviewViewModel BuildPreview(string token, ScanReceipt receipt, Subscription? subscription) => new()
    {
        Token = token,
        Period = receipt.Period,
        Subscription = subscription,
        Value = receipt.SuggestedValue,
        SuggestedValue = receipt.SuggestedValue,
        Confidence = receipt.Confidence,
        OcrStatus = receipt.Status,
        MatchMethod = receipt.MatchMethod,
        UnassignedMeterNumbers = receipt.UnassignedMeterNumbers ?? []
    };
}
