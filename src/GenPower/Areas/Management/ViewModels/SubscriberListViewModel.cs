using GenPower.Admin.Models.Entities;
using GenPower.Client.Infrastructure;

namespace GenPower.Admin.ViewModels;

public sealed record SubscriberCounts(int Total, int Active, int Metered, int Fixed);
public sealed record SubscriberListViewModel(PageResult<Subscription> Listing, SubscriberCounts Counts, Subscription? Selected);
