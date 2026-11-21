using System.ComponentModel.DataAnnotations;
using GenPower.Admin.Models.Entities;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace GenPower.Admin.ViewModels;

public sealed class MeterScanUploadViewModel
{
    [Required(ErrorMessage = "Choose a meter photo.")] public IFormFile? Photo { get; set; }
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")]
    public string Period { get; set; } = GenPower.Admin.Services.BillingRules.CurrentPeriod;
}

public sealed class MeterScanReviewViewModel
{
    [Required, StringLength(16000)] public string Token { get; set; } = "";
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")]
    public string Period { get; set; } = "";
    [Required(ErrorMessage = "Enter the new cumulative kWh reading.")]
    [Range(typeof(decimal), "0", "99999999999")] public decimal? Value { get; set; }
    [BindNever] public Subscription? Subscription { get; set; }
    [BindNever] public string OcrStatus { get; set; } = "";
    [BindNever] public string MatchMethod { get; set; } = "";
    [BindNever] public decimal? SuggestedValue { get; set; }
    [BindNever] public decimal? Confidence { get; set; }
    [BindNever] public string? ExistingReadingStatus { get; set; }
    [BindNever] public IReadOnlyList<string> UnassignedMeterNumbers { get; set; } = [];
}

public sealed class MeterScanConfirmationViewModel
{
    [Required, StringLength(16000)] public string Token { get; set; } = "";
    [Required(ErrorMessage = "Enter the new cumulative kWh reading.")]
    [Range(typeof(decimal), "0", "99999999999")] public decimal? Value { get; set; }
}

public sealed class MeterScanIdentifyViewModel
{
    [Required, StringLength(16000)] public string Token { get; set; } = "";
    [Required, StringLength(80)] public string MeterNumber { get; set; } = "";
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")] public string Period { get; set; } = "";
}
