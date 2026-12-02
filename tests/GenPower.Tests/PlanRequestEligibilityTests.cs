using System.Security.Claims;
using GenPower.Client.Controllers;
using GenPower.Client.Models.Entities;
using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GenPower.Tests;

public sealed class PlanRequestEligibilityTests
{
    [Fact]
    public async Task New_request_opens_the_separate_plan_catalogue()
    {
        var repo = new RequestRepository { Plans = Catalogue() };
        var result = Assert.IsType<RedirectToActionResult>(await Controller(repo).Edit(id: null, ct: default));
        Assert.Equal("Plans", result.ControllerName);
        Assert.Equal("Index", result.ActionName);
    }
    [Theory]
    [InlineData("All", 4)]
    [InlineData("Metered", 2)]
    [InlineData("Fixed", 2)]
    public async Task Residents_can_compare_location_eligible_cards_by_billing_option(string type, int count)
    {
        var repo = new RequestRepository { Plans = Catalogue() };
        var model = await new PlanCatalogueService(repo).GetAsync("resident-a", type, default);
        Assert.Equal(count, model.OfferCount);
        Assert.All(model.Groups.SelectMany(g => g.Offers), offer =>
        {
            Assert.True(offer.CanChoose);
            if (type != "All")
                Assert.Equal(type, offer.Plan.BillingType);
        });
        Assert.Equal("resident-a", repo.LastCustomer);
    }
    [Fact]
    public async Task Choosing_a_card_opens_review_with_its_exact_generator_plan_and_billing_option()
    {
        var repo = new RequestRepository { Plans = Catalogue() };
        var model = Assert.IsType<RequestViewModel>(Assert.IsType<ViewResult>(await Controller(repo)
            .Edit(null, default, generatorId: "generator-a", planId: "fixed-10")).Model);
        Assert.Equal("fixed-10", model.SelectedOffer!.Plan.Id);
        Assert.Equal("Fixed", model.BillingType);
        Assert.Equal("generator-a", model.GeneratorId);
    }
    [Theory]
    [InlineData("Metered", "metered-5")]
    [InlineData("Fixed", "fixed-5")]
    public async Task Current_plan_is_visible_but_cannot_be_requested_again(string type, string plan)
    {
        var repo = new RequestRepository { Plans = Catalogue(), Subscription = Current(type, plan) };
        var model = await new PlanCatalogueService(repo).GetAsync("resident-a", type, default);
        var offers = Assert.Single(model.Groups).Offers;
        Assert.False(offers.Single(o => o.IsCurrent).CanChoose);
        Assert.True(Assert.Single(offers, o => !o.IsCurrent).CanChoose);
    }
    [Fact]
    public async Task Plans_from_an_owner_without_a_covering_generator_are_not_offered()
    {
        var repo = new RequestRepository
        {
            Plans = [.. Catalogue(), new() { Id = "elsewhere", ManagerId = "other-owner", GeneratorId = "generator-c", BillingType = "Metered", Amps = 5, IsActive = true },
                new() { Id = "unassigned", ManagerId = "owner-a", BillingType = "Metered", Amps = 5, IsActive = true }]
        };
        var model = await new PlanCatalogueService(repo).GetAsync("resident-a", "All", default);
        Assert.DoesNotContain(model.Groups.SelectMany(g => g.Offers), o => o.Plan.Id is "elsewhere" or "unassigned");
    }
    [Fact]
    public async Task Missing_location_and_pending_request_have_clear_non_selectable_states()
    {
        var missing = await new PlanCatalogueService(new RequestRepository { Plans = Catalogue(), HasLocation = false }).GetAsync("resident-a", "All", default);
        Assert.False(missing.HasLocation);
        Assert.Empty(missing.Groups);
        var pending = await new PlanCatalogueService(new RequestRepository { Plans = Catalogue(), Requests = [new() { CustomerId = "resident-a", Status = "Submitted" }] }).GetAsync("resident-a", "All", default);
        Assert.True(pending.AwaitingApproval);
        Assert.All(pending.Groups.SelectMany(g => g.Offers), o => Assert.False(o.CanChoose));
    }
    [Fact]
    public async Task Replacement_credits_existing_amps_but_does_not_switch_generators()
    {
        var generators = new List<GeneratorCopy>
        {
            new() { Id = "generator-a", ManagerId = "owner-a", CapacityAmps = 10, AvailableAmps = 5, IsActive = true },
            new() { Id = "generator-b", ManagerId = "owner-a", CapacityAmps = 100, AvailableAmps = 100, IsActive = true }
        };
        List<PlanCopy> plans = [.. Catalogue(),
            new() { Id = "fixed-b", Name = "Generator B plan", ManagerId = "owner-a", GeneratorId = "generator-b", BillingType = "Fixed", Amps = 5, IsActive = true }];
        var model = await new PlanCatalogueService(new RequestRepository { Plans = plans, Generators = generators, Subscription = Current("Metered", "metered-5") }).GetAsync("resident-a", "All", default);
        Assert.True(model.Groups.Single(g => g.Generator.Id == "generator-a").Offers.Single(o => o.Plan.Id == "metered-10").CanChoose);
        var other = Assert.Single(model.Groups.Single(g => g.Generator.Id == "generator-b").Offers);
        Assert.Equal("fixed-b", other.Plan.Id);
        Assert.False(other.CanChoose);
        Assert.All(model.Groups, group => Assert.All(group.Offers, offer => Assert.Equal(group.Generator.Id, offer.Plan.GeneratorId)));
        var initial = await new PlanCatalogueService(new RequestRepository { Plans = plans, Generators = generators }).GetAsync("resident-a", "All", default);
        Assert.False(initial.Groups.Single(g => g.Generator.Id == "generator-a").Offers.Single(o => o.Plan.Id == "metered-10").CanChoose);
    }
    [Fact]
    public async Task Another_residents_draft_is_not_accessible_through_the_catalogue_url()
    {
        var repo = new RequestRepository { Requests = [new() { Id = "private-draft", CustomerId = "other-resident", Status = "Draft" }] };
        var controller = new PlansController(repo, new PlanCatalogueService(repo)) { ControllerContext = Context() };
        Assert.IsType<NotFoundResult>(await controller.Index(null, "private-draft", default));
    }
    [Fact]
    public async Task Existing_subscribers_keep_archived_plan_artwork_on_My_plan()
    {
        var url = "https://images.example.test/archived-plan.jpg";
        var repo = new RequestRepository { Plans = [new() { Id = "old", Name = "Old plan", IsActive = false, ImageUrl = url }], Subscription = Current("Metered", "old") };
        var model = Assert.IsType<RequestListViewModel>(Assert.IsType<ViewResult>(await Controller(repo).Index(default)).Model);
        Assert.Equal(url, model.CurrentPlan!.ImageUrl);
    }
    [Fact]
    public async Task Invalid_filter_values_are_rejected()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => new PlanCatalogueService(new RequestRepository()).GetAsync("resident-a", "unknown", default));
    }
    private static SubscriptionCopy Current(string type, string plan) => new() { Id = "subscription-a", CustomerId = "resident-a", GeneratorId = "generator-a", Status = "Active", PlanId = plan, PlanName = "My current plan", BillingType = type, Amps = 5 };
    private static RequestsController Controller(RequestRepository repo) => new(repo, null!, new PlanCatalogueService(repo)) { ControllerContext = Context() };
    private static ControllerContext Context() => new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "resident-a")], "Test")) } };
    private static List<PlanCopy> Catalogue() =>
    [
        new() { Id = "metered-5", ManagerId = "owner-a", GeneratorId = "generator-a", Name = "Metered Essential", BillingType = "Metered", Amps = 5, IsActive = true },
        new() { Id = "metered-10", ManagerId = "owner-a", GeneratorId = "generator-a", Name = "Metered Plus", BillingType = "Metered", Amps = 10, IsActive = true },
        new() { Id = "fixed-5", ManagerId = "owner-a", GeneratorId = "generator-a", Name = "Fixed Essential", BillingType = "Fixed", Amps = 5, IsActive = true },
        new() { Id = "fixed-10", ManagerId = "owner-a", GeneratorId = "generator-a", Name = "Fixed Plus", BillingType = "Fixed", Amps = 10, IsActive = true }
    ];
    private sealed class RequestRepository : IClientRepository
    {
        public List<PlanCopy> Plans { get; init; } = [];
        public SubscriptionCopy? Subscription
        {
            get; init;
        }
        public string? LastCustomer
        {
            get; private set;
        }
        public Task<SubscriptionCopy?> SubscriptionAsync(string id, CancellationToken ct = default)
        {
            LastCustomer = id;
            return Task.FromResult(Subscription);
        }
        public Task<List<PlanCopy>> PlansAsync(CancellationToken ct = default) => Task.FromResult(Plans);
        public Task<PlanCopy?> PlanAsync(string id, CancellationToken ct = default) => Task.FromResult(Plans.SingleOrDefault(p => p.Id == id));
        public Task<Dictionary<string, string>> PlanNamesAsync(CancellationToken ct = default) => Task.FromResult(Plans.ToDictionary(p => p.Id, p => p.Name));
        public List<PlanChangeRequest> Requests { get; init; } = [];
        public async Task<(GenPower.Client.Infrastructure.PageResult<PlanChangeRequest> Listing, bool AwaitingApproval)> RequestsPageAsync(
            string id, string term, string[] matchingPlanIds, int page, CancellationToken ct)
        {
            var requests = await RequestsAsync(id, ct);
            return (GenPower.Client.Infrastructure.PageResult<PlanChangeRequest>.Slice(requests, page), requests.Any(r => r.Status == "Submitted"));
        }
        public IQueryable<InvoiceCopy> InvoiceRecords(string id) => throw new NotSupportedException();
        public IQueryable<PaymentAttempt> PaymentRecords(string id) => throw new NotSupportedException();
        public IQueryable<MeterReadingCopy> ReadingRecords(string id) => throw new NotSupportedException();
        public bool HasLocation { get; init; } = true;
        public List<GeneratorCopy> Generators { get; init; } = [new() { Id = "generator-a", Name = "Generator A", ManagerId = "owner-a", CapacityAmps = 100, AvailableAmps = 100, IsActive = true }];
        public Task<List<PlanChangeRequest>> RequestsAsync(string id, CancellationToken ct = default) => Task.FromResult(Requests.Where(r => r.CustomerId == id).ToList());
        public Task<CustomerProfile?> ProfileAsync(string id, CancellationToken ct = default) => Task.FromResult<CustomerProfile?>(new() { Id = id, Latitude = HasLocation ? 33.8938 : null, Longitude = HasLocation ? 35.5018 : null });
        public Task<bool> LocationLockedAsync(string id, CancellationToken ct = default) => Task.FromResult(Subscription?.Status == "Active");
        public Task<List<AreaCopy>> AreasAsync(CancellationToken ct = default) => Task.FromResult(new List<AreaCopy> { new() { Id = "area-a", Name = "Hamra", IsActive = true } });
        public Task<List<GeneratorCopy>> GeneratorsAsync(double? latitude, double? longitude, CancellationToken ct = default) => Task.FromResult(Generators);
        public Task<PlanChangeRequest?> RequestAsync(string id, string customerId, CancellationToken ct = default) => Task.FromResult(Requests.SingleOrDefault(r => r.Id == id && r.CustomerId == customerId));
        public Task<List<InvoiceCopy>> InvoicesAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<InvoiceCopy?> InvoiceAsync(string id, string customerId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<PaymentAttempt>> PaymentsAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<MeterReadingCopy>> ReadingsAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();
        public void AddRequest(PlanChangeRequest request) => throw new NotSupportedException();
        public void RemoveRequest(PlanChangeRequest request) => throw new NotSupportedException();
        public void AddPayment(PaymentAttempt payment) => throw new NotSupportedException();
        public Task SaveAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
}
