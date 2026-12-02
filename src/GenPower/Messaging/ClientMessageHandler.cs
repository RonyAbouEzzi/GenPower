using GenPower.Client.Data;
using GenPower.Client.Models.Entities;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Messaging;

public sealed class ClientMessageHandler(ClientDbContext db) : IMessageHandler
{
    public async Task HandleAsync(MessageEnvelope e, CancellationToken ct)
    {
        switch (e.MessageType)
        {
            case nameof(PlanCatalogueUpdated):
                {
                    var m = e.Read<PlanCatalogueUpdated>();
                    var state = await db.CatalogueStates.FindAsync([1], ct);
                    if (state is not null && state.Version >= m.CatalogueVersion)
                        return;
                    state ??= new CatalogueState { Id = 1 };
                    if (db.Entry(state).State == EntityState.Detached)
                        db.CatalogueStates.Add(state);
                    state.Version = m.CatalogueVersion;
                    var old = await db.PlanCopies.ToListAsync(ct);
                    foreach (var p in old)
                        p.IsActive = false;
                    foreach (var p in m.Plans)
                    {
                        var row = old.SingleOrDefault(x => x.Id == p.Id);
                        if (row is null)
                        {
                            row = new PlanCopy { Id = p.Id };
                            db.PlanCopies.Add(row);
                        }
                        row.ManagerId = p.ManagerId;
                        // Older catalogue messages omit the generator. Keep any assignment already imported by the migration.
                        row.GeneratorId = p.GeneratorId ?? row.GeneratorId;
                        row.Name = p.Name;
                        row.BillingType = p.BillingType;
                        row.Amps = p.Amps;
                        row.PricePerKwh = p.PricePerKwh;
                        row.FixedMonthlyAmount = p.FixedMonthlyAmount;
                        row.IsActive = p.IsActive;
                        row.Maintenance = p.Maintenance;
                        row.ImageUrl = PlanImageUrls.IsAllowed(p.ImageUrl) ? PlanImageUrls.Normalize(p.ImageUrl) : null;
                    }

                    var areas = await db.AreaCopies.ToListAsync(ct);
                    foreach (var a in areas)
                        a.IsActive = false;
                    foreach (var a in m.Areas ?? [])
                    {
                        var row = areas.SingleOrDefault(x => x.Id == a.Id);
                        if (row is null)
                        {
                            row = new AreaCopy { Id = a.Id };
                            db.AreaCopies.Add(row);
                        }
                        row.Name = a.Name;
                        row.IsActive = a.IsActive;
                        row.Latitude = a.Latitude;
                        row.Longitude = a.Longitude;
                        row.RadiusMeters = a.RadiusMeters;
                    }
                    var generators = await db.GeneratorCopies.ToListAsync(ct);
                    foreach (var g in generators)
                        g.IsActive = false;
                    await db.GeneratorAreaCopies.ExecuteDeleteAsync(ct);
                    foreach (var g in m.Generators ?? [])
                    {
                        var row = generators.SingleOrDefault(x => x.Id == g.Id);
                        if (row is null)
                        {
                            row = new GeneratorCopy { Id = g.Id };
                            db.GeneratorCopies.Add(row);
                        }
                        row.Name = g.Name;
                        row.Location = g.Location;
                        row.ManagerId = g.ManagerId;
                        row.ManagerName = g.ManagerName;
                        row.CapacityAmps = g.CapacityAmps;
                        row.AvailableAmps = g.AvailableAmps;
                        row.IsActive = g.IsActive;
                        foreach (var area in g.AreaIds.Distinct())
                            db.GeneratorAreaCopies.Add(new()
                            {
                                GeneratorId = g.Id,
                                AreaId = area
                            });
                    }
                    break;
                }
            case nameof(SubscriptionUpdated):
                {
                    var m = e.Read<SubscriptionUpdated>();
                    await db.CustomerProfiles.FromSqlInterpolated($"SELECT * FROM customer_profiles WHERE Id={m.CustomerId} FOR UPDATE").ToListAsync(ct);
                    var row = await db.SubscriptionCopies.FindAsync([m.SubscriptionId], ct);
                    if (row is not null && row.Version >= m.Version)
                        return;
                    if (!await db.CustomerProfiles.AnyAsync(x => x.Id == m.CustomerId, ct))
                        throw new PermanentMessageException("Unknown resident.");
                    if (row is null)
                    {
                        row = new SubscriptionCopy { Id = m.SubscriptionId };
                        db.SubscriptionCopies.Add(row);
                    }
                    row.CustomerId = m.CustomerId;
                    row.GeneratorId = m.GeneratorId;
                    row.GeneratorName = m.GeneratorName;
                    row.PlanId = m.PlanId;
                    row.PlanName = m.PlanName;
                    row.Amps = m.Amps;
                    row.BillingType = m.BillingType;
                    row.PricePerKwh = m.PricePerKwh;
                    row.FixedMonthlyAmount = m.FixedMonthlyAmount;
                    row.MeterId = m.MeterId;
                    row.MeterNumber = m.MeterNumber;
                    row.Status = m.Status;
                    row.Maintenance = m.Maintenance;
                    row.Version = m.Version;
                    break;
                }
            case nameof(PlanChangeDecided):
                {
                    var m = e.Read<PlanChangeDecided>();
                    var row = await db.PlanChangeRequests.FindAsync([m.RequestId], ct) ?? throw new PermanentMessageException("Unknown request.");
                    if (row.CustomerId != m.CustomerId)
                        throw new PermanentMessageException("Request owner mismatch.");
                    if (row.DecidedAt is not null)
                        return;
                    if (m.Outcome is not ("Approved" or "Rejected"))
                        throw new PermanentMessageException("Invalid decision.");
                    row.Status = m.Outcome;
                    row.DecisionReason = m.Reason;
                    row.DecidedAt = m.DecidedAt;
                    row.ActiveSubmissionKey = null;
                    row.Version++;
                    break;
                }
            case nameof(MeterReadingPosted):
                {
                    var m = e.Read<MeterReadingPosted>();
                    var row = await db.MeterReadingCopies.FindAsync([m.ReadingId], ct);
                    if (row is not null && row.Version >= m.Version)
                        return;
                    if (row is null)
                    {
                        row = new MeterReadingCopy { Id = m.ReadingId };
                        db.MeterReadingCopies.Add(row);
                    }
                    row.MeterId = m.MeterId;
                    row.MeterNumber = m.MeterNumber;
                    row.SubscriptionId = m.SubscriptionId;
                    row.CustomerId = m.CustomerId;
                    row.Period = m.Period;
                    row.Value = m.Value;
                    row.PreviousValue = m.PreviousValue;
                    row.RecordedAt = m.RecordedAt;
                    row.Version = m.Version;
                    break;
                }
            case nameof(InvoiceUpdated):
                {
                    var m = e.Read<InvoiceUpdated>();
                    var row = await db.InvoiceCopies.FindAsync([m.InvoiceId], ct);
                    if (row is not null && row.Version >= m.Version)
                        return;
                    if (row is null)
                    {
                        row = new InvoiceCopy { Id = m.InvoiceId };
                        db.InvoiceCopies.Add(row);
                    }
                    row.Id = m.InvoiceId;
                    row.SubscriptionId = m.SubscriptionId;
                    row.CustomerId = m.CustomerId;
                    row.Period = m.Period;
                    row.BillingType = m.BillingType;
                    row.PlanName = m.PlanName;
                    row.Amps = m.Amps;
                    row.MeterId = m.MeterId;
                    row.MeterNumber = m.MeterNumber;
                    row.PreviousReading = m.PreviousReading;
                    row.CurrentReading = m.CurrentReading;
                    row.Consumption = m.Consumption;
                    row.UnitPrice = m.UnitPrice;
                    row.FixedAmount = m.FixedAmount;
                    row.Total = m.Total;
                    row.PaidAmount = m.PaidAmount;
                    row.Currency = m.Currency;
                    row.Status = m.Status;
                    row.Maintenance = m.Maintenance;
                    row.IssuedAt = m.IssuedAt;
                    row.DueDate = m.DueDate;
                    row.Version = m.Version;
                    break;
                }
            default:
                throw new PermanentMessageException("Unsupported Client message.");
        }
    }
}
