using GenPower.Contracts;
namespace GenPower.Client.ViewModels;

public sealed record PlanImageViewModel(string? ImageUrl, string Name, string BillingType)
{
    public string? Source => PlanImageUrls.IsAllowed(ImageUrl) ? PlanImageUrls.Normalize(ImageUrl) : null;
    public string Fallback => BillingType == "Fixed" ? "~/images/residence-scene.svg" : "~/images/generator-scene.svg";
}
