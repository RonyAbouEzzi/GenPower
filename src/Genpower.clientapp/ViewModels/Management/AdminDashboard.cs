using GenPower.Admin.Models.Entities;
namespace GenPower.Admin.ViewModels;

public sealed record AdminDashboard(List<Generator> Generators, List<Subscription> Subscriptions,
    List<PlanChangeRequest> Requests, List<Invoice> Invoices, List<MeterReading> Readings);
