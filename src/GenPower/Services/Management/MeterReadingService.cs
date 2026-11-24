using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.ViewModels;
using GenPower.Admin.Integrations;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed class MeterReadingService(AdminDbContext db, IAdminRepository repo, [FromKeyedServices("Management")] IOutbox outbox, MeterPhotoStorage photos, IMeterOcrService ocr)
{
    public Task<List<ManualMeterOption>> ManualMeterOptionsAsync(string period, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(period);
        var paid = PaidCustomers(period);
        return db.Subscriptions.AsNoTracking().Where(s => s.Status == "Active" && s.BillingType == "Metered" && s.Meter != null &&
                !paid.Contains(s.CustomerId))
            .OrderBy(s => s.Customer.FullName).ThenBy(s => s.Meter!.MeterNumber).ThenBy(s => s.Id)
            .Select(s => new ManualMeterOption(s.Id, s.Customer.FullName, s.Meter!.MeterNumber, s.Meter.LastReading)).ToListAsync(ct);
    }

    // Match the invoice by resident even after a transfer, while keeping the subscription query scoped.
    private IQueryable<string> PaidCustomers(string period) => db.Database.SqlQuery<string>($"""
        SELECT CustomerId AS Value FROM invoices
        WHERE Period = {period} AND (Status = 'Paid' OR PaidAmount >= Total)
        """);

    public async Task<string> SaveAsync(ReadingViewModel m, string actor, bool canManageOthers, CancellationToken ct, bool confirm = false)
    {
        var row = m.Id is null ? null : await db.MeterReadings.AsNoTracking().SingleOrDefaultAsync(r => r.Id == m.Id, ct);
        if (row?.Status == "Confirmed")
            return await CorrectConfirmedAsync(m, row, actor, canManageOthers, ct);
        return await SaveDraftCoreAsync(m, actor, canManageOthers, null, ct, confirm);
    }
    private async Task<string> CorrectConfirmedAsync(ReadingViewModel m, MeterReading info, string actor, bool canManageOthers, CancellationToken ct)
    {
        if (!m.Verified || string.IsNullOrWhiteSpace(m.CorrectionReason) || m.CorrectionReason.Trim().Length < 3 || m.CorrectionReason.Length > 500)
            throw new BusinessRuleException("Verify the corrected reading and give a correction reason.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await repo.LockSubscriptionAsync(info.SubscriptionId, ct);
        var meter = await repo.LockMeterAsync(info.MeterId, ct);
        await db.Entry(meter).ReloadAsync(ct);
        var row = await db.MeterReadings.SingleAsync(r => r.Id == info.Id, ct);
        await db.Entry(row).ReloadAsync(ct);
        if (row.CreatedBy != actor && !canManageOthers)
            throw new BusinessRuleException("This reading belongs to another collector.");
        if (row.Version != m.Version)
            throw new BusinessRuleException("This reading changed. Reload before correcting it.");
        if (row.Status != "Confirmed" || meter.LastReadingPeriod != row.Period
            || await db.Invoices.AnyAsync(i => i.CustomerId == row.CustomerId && i.Period == row.Period, ct))
            throw new BusinessRuleException("Only the latest confirmed reading can be corrected, before its invoice is issued.");
        if (m.SubscriptionId != row.SubscriptionId || m.Period != row.Period || m.Photo is not null)
            throw new BusinessRuleException("A confirmed correction can change only the kWh value; its resident, month and photo stay attached.");
        if (m.Value < row.PreviousValue || m.Value < 0 || m.Value > 99999999999m)
            throw new BusinessRuleException("The corrected cumulative reading cannot be lower than its previous value.");
        var oldValue = row.Value;
        row.Value = m.Value;
        row.Version++;
        meter.LastReading = m.Value;
        meter.Version++;
        outbox.Add(new MeterReadingPosted(row.Id, meter.Id, meter.MeterNumber, row.SubscriptionId, row.CustomerId,
            row.Period, row.Value, row.PreviousValue!.Value, DateTime.UtcNow, row.Version));
        db.AuditLogs.Add(new()
        {
            Actor = actor,
            Action = "ReadingCorrected",
            EntityId = row.Id,
            Detail = $"{oldValue} -> {row.Value} kWh: {m.CorrectionReason.Trim()}",
            CreatedAt = DateTime.UtcNow
        });
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return row.Id;
    }
    public async Task<string> SaveDraftAsync(ReadingViewModel m, string actor, bool canManageOthers, CancellationToken ct)
        => await SaveDraftCoreAsync(m, actor, canManageOthers, null, ct);

    public async Task<string> SavePhotoDraftAsync(ReadingViewModel m, ResolvedMeterScan scan, string actor, bool canManageOthers, CancellationToken ct)
        => await SaveDraftCoreAsync(m, actor, canManageOthers, scan, ct);

    private async Task<string> SaveDraftCoreAsync(ReadingViewModel m, string actor, bool canManageOthers, ResolvedMeterScan? scan, CancellationToken ct, bool confirm = false)
    {
        BillingRules.ValidatePeriod(m.Period);
        if (confirm && (m.Value is < 0 or > 99999999999m || decimal.Round(m.Value, 3) != m.Value))
            throw new BusinessRuleException("Enter a cumulative reading with at most three decimal places.");
        var s = await repo.SubscriptionAsync(m.SubscriptionId, ct) ?? throw new BusinessRuleException("Subscription not found.");
        if (s.BillingType != "Metered" || s.Meter is null)
            throw new BusinessRuleException("Fixed subscriptions do not require readings.");
        if (s.Status != "Active")
            throw new BusinessRuleException("Choose an active metered subscription.");
        if (scan is not null && (scan.Subscription.Id != s.Id || scan.Subscription.Meter?.Id != s.Meter.Id))
            throw new BusinessRuleException("The photo does not belong to this meter assignment. Scan it again.");
        if (scan is null && await PaidCustomers(m.Period).ContainsAsync(s.CustomerId, ct))
            throw new BusinessRuleException("This resident's invoice for the selected billing month is already paid.");
        var row = m.Id is null ? new MeterReading { Id = Guid.NewGuid().ToString(), MeterId = s.Meter.Id, SubscriptionId = s.Id, CustomerId = s.CustomerId, Status = "Draft", CreatedBy = actor, CreatedAt = DateTime.UtcNow, Version = confirm ? 0 : 1, OcrStatus = "No image supplied. Manual verification required." } : await db.MeterReadings.FindAsync([m.Id], ct) ?? throw new BusinessRuleException("Reading not found.");
        if (row.Status != "Draft" || row.SubscriptionId != s.Id)
            throw new BusinessRuleException("Only drafts for the same subscription can be changed.");
        if (m.Id is not null && row.CreatedBy != actor && !canManageOthers)
            throw new BusinessRuleException("This draft belongs to another collector.");
        if (m.Id is not null && row.Version != m.Version)
            throw new BusinessRuleException("This draft changed. Reopen it before saving.");
        if (m.Value < s.Meter.LastReading)
            throw new BusinessRuleException("A cumulative reading cannot be lower than the last confirmed reading.");
        if (await db.MeterReadings.IgnoreQueryFilters().AnyAsync(x => x.MeterId == s.Meter.Id && x.Period == m.Period && x.Id != row.Id, ct))
            throw new BusinessRuleException("A reading already exists for this meter and month.");
        row.ManagerId = s.ManagerId;
        row.CustomerName = s.Customer.FullName;
        row.MeterNumber = s.Meter.MeterNumber;
        row.PreviousValue = s.Meter.LastReading;
        row.Value = m.Value;
        row.Period = m.Period;
        if (m.Photo is not null)
        {
            var photo = await photos.SaveAsync(m.Photo, ct);
            var result = await ocr.ReadAsync(photo.Bytes, photo.ContentType, ct);
            var analysis = MeterImageAnalyzer.Analyze(result, (await repo.SubscriptionsAsync(ct))
                .Where(x => x.Meter is not null).Select(x => new MeterIdentity(x.Meter!.Id, x.Meter.MeterNumber)));
            if (analysis.AmbiguousMeter || (analysis.MeterId is not null && analysis.MeterId != s.Meter.Id))
                throw new BusinessRuleException("The photo identifies a different meter or several meters. Check the selected resident or use Read from photo.");
            row.PhotoFileName = photo.FileName;
            row.OcrSuggestedValue = analysis.Value;
            row.OcrConfidence = analysis.Confidence;
            row.OcrStatus = analysis.MeterId is null
                ? result.Status + " Resident selected manually; verify that the photo shows the assigned meter."
                : analysis.Status;
        }
        if (scan is not null)
        {
            AttachScan(row, scan);
        }
        await using var tx = confirm ? await db.Database.BeginTransactionAsync(ct) : null;
        if (confirm)
        {
            var subscription = await repo.LockSubscriptionAsync(row.SubscriptionId, ct);
            await db.Entry(subscription).ReloadAsync(ct);
            var meter = await repo.LockMeterAsync(row.MeterId, ct);
            await db.Entry(meter).ReloadAsync(ct);
            if (subscription.Status != "Active" || subscription.BillingType != "Metered" || subscription.ManagerId != row.ManagerId)
                throw new BusinessRuleException("The subscription changed. Reopen the reading before confirming it.");
            if (await PaidCustomers(row.Period).ContainsAsync(row.CustomerId, ct))
                throw new BusinessRuleException("This resident's invoice for the selected billing month is already paid.");
            ApplyConfirmation(row, meter, actor);
        }
        if (m.Id is null)
            db.MeterReadings.Add(row);
        else if (!confirm)
            row.Version++;
        await repo.SaveAsync(ct);
        if (tx is not null)
            await tx.CommitAsync(ct);
        return row.Id;
    }

    public Task<string?> ExistingScanStatusAsync(string meterId, string period, CancellationToken ct) =>
        db.MeterReadings.IgnoreQueryFilters().Where(row => row.MeterId == meterId && row.Period == period)
            .Select(row => row.Status).SingleOrDefaultAsync(ct);

    public Task<Dictionary<string, string>> RecordedStatusesAsync(string[] ownedMeterIds, string period, CancellationToken ct) =>
        ownedMeterIds.Length == 0 ? Task.FromResult(new Dictionary<string, string>()) :
            db.MeterReadings.IgnoreQueryFilters().Where(row => row.Period == period && ownedMeterIds.Contains(row.MeterId))
                .Select(row => new { row.MeterId, row.Status }).ToDictionaryAsync(row => row.MeterId, row => row.Status, ct);

    public async Task<string> ConfirmPhotoAsync(ResolvedMeterScan scan, decimal value, string actor, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(scan.Period);
        if (value is < 0 or > 99999999999m || decimal.Round(value, 3) != value)
            throw new BusinessRuleException("Enter a cumulative reading with at most three decimal places.");
        var meterId = scan.Subscription.Meter?.Id ?? throw new BusinessRuleException("The scanned meter is no longer assigned.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var subscription = await repo.LockSubscriptionAsync(scan.Subscription.Id, ct);
        var meter = await repo.LockMeterAsync(meterId, ct);
        await db.Entry(subscription).ReloadAsync(ct);
        await db.Entry(meter).ReloadAsync(ct);
        if (subscription.Status != "Active" || subscription.BillingType != "Metered" || meter.SubscriptionId != subscription.Id)
            throw new BusinessRuleException("The meter assignment changed. Read the photo again.");

        var existing = await db.MeterReadings.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => row.MeterId == meterId && row.Period == scan.Period, ct);
        if (existing is not null)
        {
            if (existing.Status == "Confirmed" && existing.SubscriptionId == subscription.Id && existing.CreatedBy == actor
                && existing.PhotoFileName == scan.FileName && existing.Value == value)
                return existing.Id;
            throw new BusinessRuleException("A reading already exists for this meter and billing month.");
        }

        var row = new MeterReading
        {
            Id = Guid.NewGuid().ToString(), MeterId = meter.Id, MeterNumber = meter.MeterNumber,
            SubscriptionId = subscription.Id, ManagerId = subscription.ManagerId, CustomerId = subscription.CustomerId,
            CustomerName = await db.Customers.Where(customer => customer.Id == subscription.CustomerId)
                .Select(customer => customer.FullName).SingleAsync(ct),
            Period = scan.Period, Value = value, CreatedBy = actor, CreatedAt = DateTime.UtcNow
        };
        ApplyConfirmation(row, meter, actor);
        AttachScan(row, scan);
        db.MeterReadings.Add(row);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return row.Id;
    }

    private void AttachScan(MeterReading row, ResolvedMeterScan scan)
    {
        if (scan.Staged) photos.KeepScan(scan.FileName);
        row.PhotoFileName = scan.FileName;
        row.OcrSuggestedValue = scan.SuggestedValue;
        row.OcrConfidence = scan.Confidence;
        row.OcrStatus = scan.Status;
    }

    public async Task ConfirmAsync(string id, long version, string actor, bool canManageOthers, bool verified, CancellationToken ct)
    {
        if (!verified)
            throw new BusinessRuleException("Confirm that you checked the meter and entered value.");
        var info = await db.MeterReadings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessRuleException("Reading not found.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var subscription = await repo.LockSubscriptionAsync(info.SubscriptionId, ct);
        await db.Entry(subscription).ReloadAsync(ct);
        if (subscription.Status != "Active" || subscription.BillingType != "Metered")
            throw new BusinessRuleException("Only active metered subscriptions can confirm a reading.");
        var meter = await repo.LockMeterAsync(info.MeterId, ct);
        await db.Entry(meter).ReloadAsync(ct);
        var row = await db.MeterReadings.SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new BusinessRuleException("Reading not found.");
        await db.Entry(row).ReloadAsync(ct);
        if (row.CreatedBy != actor && !canManageOthers)
            throw new BusinessRuleException("This reading belongs to another collector.");
        if (row.Status != "Draft")
            throw new BusinessRuleException("Reading is already confirmed.");
        if (row.Version != version)
            throw new BusinessRuleException("This draft changed. Reopen it and verify the current reading.");
        ApplyConfirmation(row, meter, actor);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }

    private void ApplyConfirmation(MeterReading row, Meter meter, string actor)
    {
        if (row.SubscriptionId != meter.SubscriptionId || row.Value < meter.LastReading)
            throw new BusinessRuleException("Reading does not match the assigned meter or its previous value.");
        if (meter.LastReadingPeriod is not null && string.CompareOrdinal(row.Period, meter.LastReadingPeriod) <= 0)
            throw new BusinessRuleException("Confirm readings in billing-month order.");
        row.PreviousValue = meter.LastReading;
        row.Status = "Confirmed";
        if (row.PhotoFileName is null)
            row.OcrStatus = "Manual reading confirmed.";
        row.Version++;
        meter.LastReading = row.Value;
        meter.LastReadingPeriod = row.Period;
        meter.Version++;
        outbox.Add(new MeterReadingPosted(row.Id, meter.Id, meter.MeterNumber, row.SubscriptionId, row.CustomerId, row.Period, row.Value, row.PreviousValue.Value, DateTime.UtcNow, row.Version));
        db.AuditLogs.Add(new AuditLog { Actor = actor, Action = "ReadingConfirmed", EntityId = row.Id, Detail = $"Meter {meter.MeterNumber}: {row.Value} kWh", CreatedAt = DateTime.UtcNow });
    }
    public async Task DeleteDraftAsync(string id, long version, string actor, bool canManageOthers, CancellationToken ct)
    {
        var row = await db.MeterReadings.FindAsync([id], ct) ?? throw new BusinessRuleException("Reading not found.");
        if (row.Status != "Draft" || row.CreatedBy != actor && !canManageOthers)
            throw new BusinessRuleException("Only your editable drafts can be deleted.");
        if (row.Version != version)
            throw new BusinessRuleException("This draft changed. Reopen it before deleting.");
        db.MeterReadings.Remove(row);
        await repo.SaveAsync(ct);
    }
}
