using System.ComponentModel.DataAnnotations;
using GenPower.Admin.Models.Entities;
namespace GenPower.Admin.ViewModels;

public sealed class GeneratorViewModel
{
    [StringLength(255)]
    public string? ManagerId
    {
        get; set;
    }
    public List<string> AreaIds { get; set; } = [];

    public string? Id
    {
        get; set;
    }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(200)] public string Location { get; set; } = "";
    [Range(1, 100000)] public int CapacityAmps { get; set; } = 100;
    [Range(typeof(decimal), "0.001", "2000000")] public decimal? TankLitres { get; set; }
    [Range(typeof(decimal), "0", "2000000")] public decimal? FuelLitres { get; set; }
    [Range(typeof(decimal), "0.001", "2000000")] public decimal? BurnLitresPerHour { get; set; }
    public bool RecordFuelReading { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version
    {
        get; set;
    }
}
public sealed class PlanViewModel : IValidatableObject
{
    public IFormFile? ImageUpload { get; set; }
    public IFormFile? CameraPhoto { get; set; }
    public bool RemoveImage { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? ExistingImageUrl { get; set; }
    [StringLength(GenPower.Contracts.PlanImageUrls.MaxLength, ErrorMessage = "The image URL cannot exceed 2,048 characters.")]
    public string? ImageUrl
    {
        get; set;
    }

    [Required(ErrorMessage = "Choose a generator for this plan."), StringLength(36)]
    public string? GeneratorId { get; set; }

    public string? Id
    {
        get; set;
    }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, RegularExpression("^(Metered|Fixed)$")] public string BillingType { get; set; } = "Metered";
    [Range(1, 1000)] public int Amps { get; set; } = 5;
    [Range(typeof(decimal), "0.0001", "100000")]
    public decimal? PricePerKwh
    {
        get; set;
    }
    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal? FixedMonthlyAmount
    {
        get; set;
    }
    [Range(typeof(decimal), "0", "1000000")]
    public decimal Maintenance
    {
        get; set;
    }
    [Range(0, long.MaxValue)]
    public long Version
    {
        get; set;
    }
    public bool IsActive { get; set; } = true;
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!GenPower.Contracts.PlanImageUrls.IsExternalAllowed(ImageUrl))
            yield return new("Enter a full HTTPS image URL without a username or password, or leave it blank.", [nameof(ImageUrl)]);
        if (decimal.Round(Maintenance, 2) != Maintenance)
            yield return new("Maintenance must have at most two decimal places.", [nameof(Maintenance)]);
        if (PricePerKwh is { } rate && decimal.Round(rate, 4) != rate)
            yield return new("Use at most four decimals for a kWh price.", [nameof(PricePerKwh)]);
        if (FixedMonthlyAmount is { } amount && decimal.Round(amount, 2) != amount)
            yield return new("Use at most two decimals for a fixed amount.", [nameof(FixedMonthlyAmount)]);
        if (BillingType == "Metered" && (PricePerKwh is null || FixedMonthlyAmount is not null))
            yield return new("Metered plans need a kWh price and no fixed charge.", [nameof(PricePerKwh)]);
        if (BillingType == "Fixed" && (FixedMonthlyAmount is null || PricePerKwh is not null))
            yield return new("Fixed plans need a monthly amount and no kWh charge.", [nameof(FixedMonthlyAmount)]);
    }
}
public sealed class AssignmentViewModel
{
    [Required] public string CustomerId { get; set; } = "";
    [Required] public string GeneratorId { get; set; } = "";
    [Required] public string PlanId { get; set; } = "";
    [StringLength(80)]
    public string? MeterNumber
    {
        get; set;
    }
    [Range(typeof(decimal), "0", "99999999999")]
    public decimal InitialReading
    {
        get; set;
    }
    public List<Customer> Customers { get; set; } = []; public List<Generator> Generators { get; set; } = []; public List<Plan> Plans { get; set; } = [];
}
public sealed class DecisionViewModel
{
    [Required] public string Id { get; set; } = "";
    [Required, RegularExpression("^(Approved|Rejected)$")] public string Outcome { get; set; } = "Approved";
    [StringLength(500)]
    public string? Reason
    {
        get; set;
    }
    [StringLength(36)]
    public string? GeneratorId
    {
        get; set;
    }
    [StringLength(80)]
    public string? MeterNumber
    {
        get; set;
    }
    public decimal InitialReading
    {
        get; set;
    }
}
public sealed class ReadingViewModel
{
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool IsConfirmed
    {
        get; set;
    }
    public long? Version
    {
        get; set;
    }
    public bool Verified
    {
        get; set;
    }
    [StringLength(500)]
    public string? CorrectionReason
    {
        get; set;
    }

    public string? Id
    {
        get; set;
    }
    [Required] public string SubscriptionId { get; set; } = "";
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")] public string Period { get; set; } = GenPower.Admin.Services.BillingRules.CurrentPeriod;
    [Range(typeof(decimal), "0", "99999999999")]
    public decimal Value
    {
        get; set;
    }
    public IFormFile? Photo
    {
        get; set;
    }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public IReadOnlyList<ManualMeterOption> MeterOptions { get; set; } = [];
}

public sealed record ManualMeterOption(string Id, string Resident, string MeterNumber, decimal? PreviousReading);

public sealed class IssueInvoiceViewModel
{
    [Required] public string SubscriptionId { get; set; } = "";
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")] public string Period { get; set; } = GenPower.Admin.Services.BillingRules.CurrentPeriod;
    public List<Subscription> Subscriptions { get; set; } = [];
}
public sealed class StaffViewModel
{
    [Required, StringLength(100)] public string DisplayName { get; set; } = "";
    [StringLength(100)] public string? BusinessName { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? AssignedBusinessName { get; set; }
    public string? ManagerId
    {
        get; set;
    }
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 10), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required, RegularExpression("^(Admin|Manager|Staff|Collector)$")] public string Role { get; set; } = "Staff";
}
