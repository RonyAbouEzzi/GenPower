using System.Security.Claims;
using GenPower.Client.Controllers;
using GenPower.Client.Models.Entities;
using GenPower.Client.Repositories;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GenPower.Tests;

public sealed class PlanRequestEligibilityTests
{
    [Fact]
    public async Task New_resident_can_choose_their_initial_billing_option_and_plan()
    {
        var repo = new RequestRepository { Plans = Catalogue() };
        var controller = Controller(repo);
        var edit = Assert.IsType<RequestViewModel>(Assert.IsType<ViewResult>(await controller.Edit(id: null, ct: default)).Model);
        var list = Assert.IsType<RequestListViewModel>(Assert.IsType<ViewResult>(await controller.Index(default)).Model);
        Assert.False(edit.HasSubscription);
        Assert.False(list.HasSubscription);
        Assert.Equal(2, edit.AvailablePlans.Count);
        Assert.All(edit.AvailablePlans, plan => Assert.Equal("Metered", plan.BillingType));
        var fixedChoice = Assert.IsType<RequestViewModel>(Assert.IsType<ViewResult>(await controller.Edit(id: null, ct: default, billingType: "Fixed")).Model);
        Assert.Equal(2, fixedChoice.AvailablePlans.Count);
        Assert.All(fixedChoice.AvailablePlans, plan => Assert.Equal("Fixed", plan.BillingType));
        Assert.Null(edit.CurrentPlanName);
        Assert.Equal("resident-a", repo.LastCustomer);
    }

    [Theory]
    [InlineData("Metered", "metered-5", "metered-10")]
    [InlineData("Fixed", "fixed-5", "fixed-10")]
    public async Task Assigned_resident_defaults_to_current_option_and_can_choose_the_other(string billing, string current, string expected)
    {
        var repo = new RequestRepository
        {
            Plans = Catalogue(),
            Subscription = new() { Id = "subscription-a", CustomerId = "resident-a", GeneratorId = "generator-a", Status = "Active", PlanId = current, PlanName = "My current plan", BillingType = billing }
        };
        var model = Assert.IsType<RequestViewModel>(Assert.IsType<ViewResult>(await Controller(repo).Edit(id: null, ct: default)).Model);
        Assert.True(model.HasSubscription);
        Assert.Equal("My current plan", model.CurrentPlanName);
        Assert.Equal(expected, Assert.Single(model.AvailablePlans).Id);
        var other = billing == "Metered" ? "Fixed" : "Metered";
        var replacement = Assert.IsType<RequestViewModel>(Assert.IsType<ViewResult>(await Controller(repo).Edit(id: null, ct: default, billingType: other)).Model);
        Assert.Equal(2, replacement.AvailablePlans.Count);
        Assert.All(replacement.AvailablePlans, plan => Assert.Equal(other, plan.BillingType));
    }

    [Fact]
    public async Task Assigned_resident_with_no_alternative_is_distinct_from_an_unassigned_resident()
    {
        var repo = new RequestRepository
        {
            Plans = [Catalogue()[0]],
            Subscription = new() { Id = "subscription-a", CustomerId = "resident-a", GeneratorId = "generator-a", Status = "Active", PlanId = "metered-5", PlanName = "Metered Essential", BillingType = "Metered" }
        };
        var model = Assert.IsType<RequestViewModel>(Assert.IsType<ViewResult>(await Controller(repo).Edit(id: null, ct: default)).Model);
        Assert.True(model.HasSubscription);
        Assert.Empty(model.AvailablePlans);
        Assert.Equal("Metered Essential", model.CurrentPlanName);
    }

    private static RequestsController Controller(RequestRepository repo) => new(repo, null!)
    {
        ControllerContext = new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "resident-a")], "Test"))
            }
        }
    };

    private static List<PlanCopy> Catalogue() =>
    [
        new() { Id = "metered-5", ManagerId="owner-a", Name = "Metered Essential", BillingType = "Metered", Amps = 5, IsActive = true },
        new() { Id = "metered-10", ManagerId="owner-a", Name = "Metered Plus", BillingType = "Metered", Amps = 10, IsActive = true },
        new() { Id = "fixed-5", ManagerId="owner-a", Name = "Fixed Essential", BillingType = "Fixed", Amps = 5, IsActive = true },
        new() { Id = "fixed-10", ManagerId="owner-a", Name = "Fixed Plus", BillingType = "Fixed", Amps = 10, IsActive = true }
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
        public Task<Dictionary<string, string>> PlanNamesAsync(CancellationToken ct = default) => Task.FromResult(Plans.ToDictionary(p => p.Id, p => p.Name));
        public Task<List<PlanChangeRequest>> RequestsAsync(string id, CancellationToken ct = default) => Task.FromResult(new List<PlanChangeRequest>());
        public Task<CustomerProfile?> ProfileAsync(string id, CancellationToken ct = default) => Task.FromResult<CustomerProfile?>(new() { Id = id, Latitude = 33.8938, Longitude = 35.5018 });
        public Task<bool> LocationLockedAsync(string id, CancellationToken ct = default) => Task.FromResult(Subscription?.Status == "Active");
        public Task<List<AreaCopy>> AreasAsync(CancellationToken ct = default) => Task.FromResult(new List<AreaCopy> { new() { Id = "area-a", Name = "Hamra", IsActive = true } });
        public Task<List<GeneratorCopy>> GeneratorsAsync(double? latitude, double? longitude, CancellationToken ct = default) => Task.FromResult(new List<GeneratorCopy> { new() { Id = "generator-a", Name = "Generator A", ManagerId = "owner-a", IsActive = true } });
        public Task<PlanChangeRequest?> RequestAsync(string id, string customerId, CancellationToken ct = default) => throw new NotSupportedException();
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
