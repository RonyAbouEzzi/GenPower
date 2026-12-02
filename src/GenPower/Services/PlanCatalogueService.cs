using GenPower.Client.Repositories;
using GenPower.Client.ViewModels;
using GenPower.Contracts;
namespace GenPower.Client.Services;

/// <summary>Builds location-eligible offers using only the resident's authenticated local projection.</summary>
public sealed class PlanCatalogueService(IClientRepository repo)
{
    public async Task<PlanCatalogueViewModel> GetAsync(string customerId, string? billingType, CancellationToken ct)
    {
        var filter = string.IsNullOrWhiteSpace(billingType) ? "All" : billingType;
        if (filter is not ("All" or "Metered" or "Fixed"))
            throw new BusinessRuleException("Choose All plans, Metered, or Fixed monthly.");
        // Repository queries share one scoped DbContext and must run sequentially.
        var profile = await repo.ProfileAsync(customerId, ct);
        var subscription = await repo.SubscriptionAsync(customerId, ct);
        var pending = (await repo.RequestsAsync(customerId, ct)).Any(r => r.Status == "Submitted");
        var model = new PlanCatalogueViewModel
        {
            BillingType = filter,
            HasLocation = Geography.ValidPoint(profile?.Latitude, profile?.Longitude),
            LocationLabel = profile?.Address ?? "",
            Subscription = subscription,
            AwaitingApproval = pending
        };
        if (!model.HasLocation)
            return model;
        var generators = await repo.GeneratorsAsync(profile!.Latitude, profile.Longitude, ct);
        var plans = await repo.PlansAsync(ct);
        foreach (var generator in generators.Where(g => g.IsActive && !string.IsNullOrWhiteSpace(g.ManagerId)))
        {
            var active = subscription?.Status == "Active";
            var sameConnection = active && subscription!.GeneratorId == generator.Id;
            var capacity = Math.Min(generator.CapacityAmps, generator.AvailableAmps + (sameConnection ? subscription!.Amps : 0));
            var offers = plans.Where(p => p.IsActive && p.GeneratorId == generator.Id && p.ManagerId == generator.ManagerId
                    && (filter == "All" || p.BillingType == filter))
                .OrderBy(p => p.BillingType).ThenBy(p => p.Amps).ThenBy(p => p.Name)
                .Select(p => new PlanOfferViewModel(p, generator, sameConnection && p.Id == subscription!.PlanId,
                    active && !sameConnection, p.Amps <= capacity, pending)).ToList();
            if (offers.Count > 0)
                model.Groups.Add(new(generator, offers));
        }
        return model;
    }
}
