using GenPower.Admin.Models.Entities;
using GenPower.Contracts;
namespace GenPower.Admin.Messaging;

public static class SnapshotFactory
{
    public static PlanSnapshot Plan(Plan p) => new(p.Id, p.Name, p.BillingType, p.Amps, p.PricePerKwh, p.FixedMonthlyAmount, p.IsActive, p.ManagerId, p.Maintenance, p.ImageUrl, p.GeneratorId);
    public static SubscriptionUpdated Subscription(Subscription s) => new(s.Id, s.CustomerId, s.GeneratorId, s.Generator.Name, s.PlanId, s.Plan.Name, s.Amps, s.BillingType,
     s.Plan.PricePerKwh, s.Plan.FixedMonthlyAmount, s.BillingType == "Metered" ? s.Meter?.Id : null, s.BillingType == "Metered" ? s.Meter?.MeterNumber : null, s.Status, s.Version, s.Plan.Maintenance);
    public static InvoiceUpdated Invoice(Invoice i) => new(i.Id, i.SubscriptionId, i.CustomerId, i.Period, i.BillingType, i.PlanName, i.Amps, i.MeterId, i.MeterNumber,
     i.PreviousReading, i.CurrentReading, i.Consumption, i.UnitPrice, i.FixedAmount, i.Total, i.PaidAmount, i.Currency, i.Status, i.IssuedAt, i.DueDate, i.Version, i.Maintenance);
}
