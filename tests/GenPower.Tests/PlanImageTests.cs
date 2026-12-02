using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using GenPower.Admin.Messaging;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using GenPower.Contracts;
namespace GenPower.Tests;

public sealed class PlanImageTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("https://images.example.test/plan.jpg")]
    [InlineData(" https://images.example.test/render?id=1&width=800 ")]
    public void Optional_https_image_urls_are_accepted(string? url) => Assert.True(PlanImageUrls.IsAllowed(url));

    [Theory]
    [InlineData("http://images.example.test/plan.jpg")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,AA==")]
    [InlineData("file:///C:/private/image.jpg")]
    [InlineData("/images/private.jpg")]
    [InlineData("//images.example.test/plan.jpg")]
    [InlineData("https://username:password@images.example.test/plan.jpg")]
    [InlineData("https://images.example.test/plan\n.jpg")]
    public void Unsafe_or_non_https_urls_are_rejected(string url) => Assert.False(PlanImageUrls.IsAllowed(url));

    [Fact]
    public void Overlong_urls_are_rejected_and_whitespace_is_normalized()
    {
        Assert.False(PlanImageUrls.IsAllowed("https://images.example.test/" + new string('x', 2048)));
        Assert.Null(PlanImageUrls.Normalize("   "));
        Assert.Equal("https://images.example.test/plan.jpg", PlanImageUrls.Normalize(" https://images.example.test/plan.jpg "));
    }
    [Fact]
    public async Task Plan_editor_and_service_both_reject_invalid_urls()
    {
        var model = new PlanViewModel { Name = "Test plan", GeneratorId = "test-generator", BillingType = "Fixed", FixedMonthlyAmount = 50, ImageUrl = "javascript:alert(1)" };
        var results = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(model, new ValidationContext(model), results, true));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(model.ImageUrl)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => new CatalogueService(null!, null!, null!).SavePlanAsync(model, "actor", default));
    }
    [Fact]
    public void Image_url_roundtrips_in_the_existing_catalogue_message()
    {
        var plan = new GenPower.Admin.Models.Entities.Plan { Id = "p", Name = "Plan", BillingType = "Fixed", Amps = 5, FixedMonthlyAmount = 50, IsActive = true, ImageUrl = "https://images.example.test/plan.jpg" };
        var envelope = MessageEnvelope.Create(new PlanCatalogueUpdated(1, [SnapshotFactory.Plan(plan)]));
        var received = JsonSerializer.Deserialize<MessageEnvelope>(envelope.Serialize(), MessageEnvelope.Json)!;
        Assert.Equal(plan.ImageUrl, Assert.Single(received.Read<PlanCatalogueUpdated>().Plans).ImageUrl);
        Assert.Equal("admin.plans.updated", MessageRoutes.For(received.MessageType));
    }
    [Fact]
    public void Legacy_catalogues_without_images_and_invalid_rendering_urls_use_local_fallbacks()
    {
        var plan = JsonSerializer.Deserialize<PlanSnapshot>("""{"id":"p","name":"Legacy","billingType":"Metered","amps":5,"pricePerKwh":0.35,"isActive":true}""", MessageEnvelope.Json)!;
        Assert.Null(plan.ImageUrl);
        var image = new GenPower.Client.ViewModels.PlanImageViewModel("javascript:alert(1)", "Plan", "Metered");
        Assert.Null(image.Source);
        Assert.Equal("~/images/generator-scene.svg", image.Fallback);
        Assert.Equal("~/images/residence-scene.svg", (image with
        {
            BillingType = "Fixed"
        }).Fallback);
    }
}
