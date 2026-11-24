using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using GenPower.Client.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager,Staff,Collector")]
[Area("Management")]
public sealed class ReadingsController(IAdminRepository repo, MeterReadingService service, MeterPhotoStorage photos,
    MeterScanService scans) : OperationController
{
    private bool CanManageOthers => User.IsInRole("Admin") || User.IsInRole("Manager") || User.IsInRole("Staff");
    public async Task<IActionResult> Index(string? period, string? status, string? q, CancellationToken ct, int page = 1)
    {
        var term = ListSearch.Normalize(q);
        ViewData["ListSearch"] = term;
        var model = new ReadingListViewModel
        {
            Period = period ?? BillingRules.CurrentPeriod,
            Status = status is ReadingListRow.Missing or ReadingListRow.NotRequired or "Draft" or "Confirmed" ? status : "all"
        };
        if (await ExecuteAsync(() => { BillingRules.ValidatePeriod(model.Period); return Task.CompletedTask; }))
        {
            var monthReadings = repo.ReadingRecords().Where(r => r.Period == model.Period);
            var readings = await monthReadings.ToListAsync(ct);
            var subscriptions = await repo.SubscriptionRecords().Where(s => s.Status == "Active" ||
                monthReadings.Any(r => r.SubscriptionId == s.Id)).ToDictionaryAsync(s => s.Id, ct);
            var recordedSubscriptions = readings.Select(r => r.SubscriptionId).ToHashSet();
            var awaiting = subscriptions.Values.Where(s => s.Status == "Active" && !recordedSubscriptions.Contains(s.Id)).ToList();
            // A reading may belong to a previous manager. Use only its status for the current meter.
            var unmatchedMeters = awaiting.Where(s => s.BillingType == "Metered" && s.Meter is not null)
                .Select(s => s.Meter!.Id).ToArray();
            var statuses = await service.RecordedStatusesAsync(unmatchedMeters, model.Period, ct);
            model.MonthRows = readings.Select(r => new ReadingListRow(r.Status, r, subscriptions.GetValueOrDefault(r.SubscriptionId)))
                .Concat(awaiting.Select(s =>
                {
                    var recordedStatus = s.Meter is { } meter ? statuses.GetValueOrDefault(meter.Id) : null;
                    var status = s.BillingType == "Metered" ? recordedStatus ?? ReadingListRow.Missing : ReadingListRow.NotRequired;
                    return new ReadingListRow(status, null, s);
                }))
                .OrderBy(row => row.Status switch { ReadingListRow.Missing => 0, "Draft" => 1, "Confirmed" => 2, _ => 3 })
                .ThenBy(row => row.SubscriberName).ThenBy(row => row.Reading?.Id ?? row.Subscription?.Id).ToList();
            model.SearchRows = model.MonthRows.Where(row => ListSearch.Matches(term, row.SubscriberName, row.MeterNumber,
                row.Status, row.Subscription?.Generator.Name)).ToList();
            var filtered = model.Status == "all" ? model.SearchRows : model.SearchRows.Where(row => row.Status == model.Status).ToList();
            var listing = PageResult<ReadingListRow>.Slice(filtered, page);
            model.Rows = listing.Items;
            model.PageInfo = listing.Info;
            var billed = (await repo.InvoiceRecords().Where(i => i.Period == model.Period).Select(i => i.CustomerId).ToListAsync(ct)).ToHashSet();
            model.EditableIds = model.Rows.Select(row => row.Reading).OfType<GenPower.Admin.Models.Entities.MeterReading>()
                .Where(r => subscriptions.ContainsKey(r.SubscriptionId) && (r.CreatedBy == ActorId || CanManageOthers)
                && (r.Status == "Draft" || r.Status == "Confirmed" && r.Meter.LastReadingPeriod == r.Period && !billed.Contains(r.CustomerId)))
                .Select(r => r.Id).ToHashSet();
        }
        return View(model);
    }

    [HttpGet]
    public IActionResult Scan(string? period) => View(new MeterScanUploadViewModel { Period = period ?? BillingRules.CurrentPeriod });

    [HttpPost, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Scan(MeterScanUploadViewModel model, CancellationToken ct, bool batch = false)
    {
        MeterScanReviewViewModel? preview = null;
        if (!ModelState.IsValid || !await ExecuteAsync(async () =>
            preview = await scans.ScanAsync(model.Photo!, model.Period, ActorId, ct)))
            return batch ? ValidationFailure() : View(model);
        ModelState.Clear();
        return await ScanReviewAsync(preview!, batch, ct);
    }

    [HttpPost]
    public async Task<IActionResult> IdentifyScan(MeterScanIdentifyViewModel model, CancellationToken ct, bool batch = false)
    {
        MeterScanReviewViewModel? preview = null;
        if (ModelState.IsValid && await ExecuteAsync(async () =>
            preview = await scans.IdentifyAsync(model.Token, model.MeterNumber, ActorId, ct)))
        {
            ModelState.Clear(); // The newly protected receipt must replace the original unmatched token.
            return await ScanReviewAsync(preview!, batch, ct);
        }
        if (!await ExecuteAsync(async () => preview = await scans.PreviewAsync(model.Token, ActorId, ct)))
        {
            if (batch) return ValidationFailure();
            FlashErrors();
            return RedirectToAction(nameof(Scan));
        }
        ViewData["EnteredMeterNumber"] = model.MeterNumber;
        return await ScanReviewAsync(preview!, batch, ct);
    }

    [HttpPost]
    public async Task<IActionResult> ConfirmScan(MeterScanConfirmationViewModel model, CancellationToken ct, bool batch = false)
    {
        string? id = null;
        if (ModelState.IsValid && await ExecuteAsync(async () =>
        {
            var scan = await scans.ResolveAsync(model.Token, ActorId, ct);
            id = await service.ConfirmPhotoAsync(scan, model.Value!.Value, ActorId, ct);
        }))
        {
            if (batch) return Json(new { readingId = id });
            TempData["Success"] = "Reading confirmed and queued for the resident.";
            return RedirectToAction(nameof(Details), new { id });
        }

        MeterScanReviewViewModel? preview = null;
        if (await ExecuteAsync(async () => preview = await scans.PreviewAsync(model.Token, ActorId, ct)))
        {
            preview!.Value = model.Value;
            return await ScanReviewAsync(preview, batch, ct);
        }
        if (batch) return ValidationFailure();
        FlashErrors();
        return RedirectToAction(nameof(Scan));
    }

    private async Task<IActionResult> ScanReviewAsync(MeterScanReviewViewModel preview, bool batch, CancellationToken ct)
    {
        if (preview.Subscription?.Meter is { } meter)
            preview.ExistingReadingStatus = await service.ExistingScanStatusAsync(meter.Id, preview.Period, ct);
        ViewData["BatchPhoto"] = batch;
        return batch ? PartialView("_MeterScanReview", preview) : View("ScanReview", preview);
    }

    private IActionResult ValidationFailure() => UnprocessableEntity(new
    {
        message = string.Join(" ", ModelState.Values.SelectMany(state => state.Errors).Select(error => error.ErrorMessage))
    });

    [HttpPost]
    public async Task<IActionResult> SaveScan(MeterScanReviewViewModel model, CancellationToken ct)
    {
        string? id = null;
        if (ModelState.IsValid && await ExecuteAsync(async () =>
        {
            var scan = await scans.ResolveAsync(model.Token, ActorId, ct);
            var draft = new ReadingViewModel { SubscriptionId = scan.Subscription.Id, Period = model.Period, Value = model.Value!.Value };
            id = await service.SavePhotoDraftAsync(draft, scan, ActorId, CanManageOthers, ct);
        }))
        {
            TempData["Success"] = "Photo reading saved for the matched resident. Verify the meter and kWh values, then confirm.";
            return RedirectToAction(nameof(Details), new
            {
                id
            });
        }
        MeterScanReviewViewModel? preview = null;
        if (!await ExecuteAsync(async () => preview = await scans.PreviewAsync(model.Token, ActorId, ct)))
        {
            FlashErrors();
            return RedirectToAction(nameof(Scan));
        }
        preview!.Period = model.Period;
        preview.Value = model.Value;
        return await ScanReviewAsync(preview, false, ct);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ScanPhoto(string token)
    {
        try
        {
            var path = scans.PhotoPath(token, ActorId);
            return PhysicalFile(path, Path.GetExtension(path) == ".png" ? "image/png" : "image/jpeg");
        }
        catch (BusinessRuleException) { return NotFound(); }
    }
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        var r = (await repo.ReadingsAsync(ct)).SingleOrDefault(x => x.Id == id);
        if (r is null)
            return NotFound();
        var subscription = (await repo.SubscriptionsAsync(ct)).SingleOrDefault(s => s.Id == r.SubscriptionId);
        ViewBag.CanConfirm = subscription is { Status: "Active", BillingType: "Metered" };
        ViewBag.CanCorrect = subscription is not null && r.Status == "Confirmed" && (r.CreatedBy == ActorId || CanManageOthers)
            && r.Meter.LastReadingPeriod == r.Period
            && !(await repo.InvoicesAsync(ct)).Any(i => i.CustomerId == r.CustomerId && i.Period == r.Period);
        return View(r);
    }
    [HttpGet]
    public async Task<IActionResult> Edit(string? id, string? subscriptionId, string? period, CancellationToken ct)
    {
        var m = new ReadingViewModel { Period = period ?? BillingRules.CurrentPeriod, SubscriptionId = subscriptionId ?? "" };
        if (id is not null)
        {
            var r = (await repo.ReadingsAsync(ct)).SingleOrDefault(x => x.Id == id);
            if (r is null)
                return NotFound();
            if (r.CreatedBy != ActorId && !CanManageOthers || !(await repo.SubscriptionsAsync(ct)).Any(s => s.Id == r.SubscriptionId))
                return Forbid();
            if (r.Status == "Confirmed" && (r.Meter.LastReadingPeriod != r.Period
                || (await repo.InvoicesAsync(ct)).Any(i => i.CustomerId == r.CustomerId && i.Period == r.Period)))
            {
                TempData["Error"] = "Only the latest confirmed reading can be corrected, before its invoice is issued.";
                return RedirectToAction(nameof(Details), new
                {
                    id
                });
            }
            m.Version = r.Version;
            m.Id = r.Id;
            m.SubscriptionId = r.SubscriptionId;
            m.Period = r.Period;
            m.Value = r.Value;
        }
        await Populate(m, ct);
        return View(m);
    }
    [HttpPost, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Edit(ReadingViewModel model, CancellationToken ct, string? intent = null)
    {
        string? id = null;
        var confirm = intent == "confirm";
        if (!ModelState.IsValid || !await ExecuteAsync(async () => id = await service.SaveAsync(model, ActorId, CanManageOthers, ct, confirm)))
        {
            await Populate(model, ct);
            return View(model);
        }
        TempData["Success"] = confirm ? "Reading confirmed and queued for the resident." : "Reading saved.";
        return RedirectToAction(nameof(Details), new
        {
            id
        });
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ManualMeterOptions(string? period, CancellationToken ct)
    {
        List<ManualMeterOption>? options = null;
        if (!await ExecuteAsync(async () => options = await service.ManualMeterOptionsAsync(period ?? "", ct)))
            return ValidationFailure();
        return Json(options);
    }
    [HttpPost]
    public async Task<IActionResult> Confirm(string id, long version, bool verified, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.ConfirmAsync(id, version, ActorId, CanManageOthers, verified, ct)))
            TempData["Success"] = "Reading confirmed and queued for the resident.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Details), new
        {
            id
        });
    }
    [HttpPost]
    public async Task<IActionResult> Delete(string id, long version, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.DeleteDraftAsync(id, version, ActorId, CanManageOthers, ct)))
            TempData["Success"] = "Draft deleted.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index));
    }
    public async Task<IActionResult> Photo(string id, CancellationToken ct)
    {
        var r = (await repo.ReadingsAsync(ct)).SingleOrDefault(x => x.Id == id);
        if (r?.PhotoFileName is null)
            return NotFound();
        var path = photos.Resolve(r.PhotoFileName);
        if (!System.IO.File.Exists(path))
            return NotFound();
        return PhysicalFile(path, Path.GetExtension(path) == ".png" ? "image/png" : "image/jpeg");
    }
    private async Task Populate(ReadingViewModel m, CancellationToken ct)
    {
        if (m.Id is null)
        {
            if (!ModelState.TryGetValue(nameof(m.Period), out var periodState) || periodState.Errors.Count == 0)
                await ExecuteAsync(async () => m.MeterOptions = await service.ManualMeterOptionsAsync(m.Period, ct));
            return;
        }

        var row = await repo.ReadingRecords().SingleOrDefaultAsync(r => r.Id == m.Id, ct);
        if (row is null || row.CreatedBy != ActorId && !CanManageOthers)
            return;
        var subscription = await repo.SubscriptionRecords().SingleOrDefaultAsync(s => s.Id == row.SubscriptionId, ct);
        if (subscription is null)
            return;
        m.IsConfirmed = row.Status == "Confirmed";
        m.SubscriptionId = row.SubscriptionId;
        m.MeterOptions = [new(row.SubscriptionId, row.CustomerName ?? subscription.Customer.FullName,
            row.MeterNumber ?? row.Meter.MeterNumber, m.IsConfirmed ? row.PreviousValue : row.Meter.LastReading)];
    }
}
