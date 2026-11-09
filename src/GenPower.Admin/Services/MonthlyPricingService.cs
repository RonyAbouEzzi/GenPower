using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed class MonthlyPricingService(AdminDbContext db)
{
    public async Task<MonthlyPricesViewModel> ReadAsync(string period, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(period);
        var plans = await db.Plans.AsNoTracking().Where(p => p.IsActive || db.Subscriptions.Any(s => s.PlanId == p.Id))
            .OrderBy(p => p.BillingType).ThenBy(p => p.Amps).ToListAsync(ct);
        var saved = await db.PlanMonthlyPrices.AsNoTracking().Where(p => p.Period == period).ToListAsync(ct);
        return new(period, plans.Select(p =>
        {
            var price = saved.SingleOrDefault(x => x.PlanId == p.Id);
            return new MonthlyPriceRow(p.Id, p.Name, p.BillingType, p.Amps,
                p.BillingType == "Fixed" ? price?.FixedMonthlyAmount ?? p.FixedMonthlyAmount!.Value : price?.PricePerKwh ?? p.PricePerKwh!.Value, price?.Version ?? 0);
        }).ToList());
    }
    public async Task SaveAsync(MonthlyPriceEditViewModel m, string actor, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(m.Period);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var plan = await LockPlanAsync(m.PlanId, ct);
        if (m.Price <= 0 || m.Price > (plan.BillingType == "Metered" ? 100000m : 1000000m)
            || decimal.Round(m.Price, plan.BillingType == "Metered" ? 4 : 2) != m.Price)
            throw new BusinessRuleException("Use a positive price, with at most four decimals per kWh or two decimals for a fixed amount.");
        var row = await db.PlanMonthlyPrices.SingleOrDefaultAsync(p => p.PlanId == m.PlanId && p.Period == m.Period, ct);
        if ((row?.Version ?? 0) != m.Version)
            throw new BusinessRuleException("This month's price changed. Reload before saving.");
        if (row is null)
        {
            row = new()
            {
                ManagerId = plan.ManagerId,
                PlanId = plan.Id,
                Period = m.Period,
                BillingType = plan.BillingType
            };
            db.PlanMonthlyPrices.Add(row);
        }
        row.PricePerKwh = plan.BillingType == "Metered" ? m.Price : null;
        row.FixedMonthlyAmount = plan.BillingType == "Fixed" ? m.Price : null;
        row.Version++;
        db.AuditLogs.Add(new()
        {
            Actor = actor,
            Action = "MonthlyPriceSaved",
            EntityId = plan.Id,
            Detail = $"{m.Period}: {m.Price} ({plan.BillingType}); issued invoices unchanged",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    // Freeze defaults for every plan before any run, including meters still awaiting readings.
    public async Task EnsureMonthAsync(string period, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(period);
        var ids = await db.Plans.AsNoTracking().Where(p => p.IsActive || db.Subscriptions.Any(s => s.PlanId == p.Id))
            .OrderBy(p => p.Id).Select(p => p.Id).ToListAsync(ct);
        foreach (var id in ids)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var plan = await LockPlanAsync(id, ct);
            await GetOrCreateAsync(plan, period, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
    }
    public async Task<Plan> LockPlanAsync(string id, CancellationToken ct)
    {
        var plan = (await db.Plans.FromSqlInterpolated($"SELECT * FROM plans WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault()
            ?? throw new BusinessRuleException("Plan not found.");
        await db.Entry(plan).ReloadAsync(ct);
        return plan;
    }
    public async Task<PlanMonthlyPrice> GetOrCreateAsync(Plan plan, string period, CancellationToken ct)
    {
        var price = await db.PlanMonthlyPrices.SingleOrDefaultAsync(p => p.PlanId == plan.Id && p.Period == period, ct);
        if (price is not null)
        {
            await db.Entry(price).ReloadAsync(ct);
            return price;
        }
        price = new()
        {
            ManagerId = plan.ManagerId,
            PlanId = plan.Id,
            Period = period,
            BillingType = plan.BillingType,
            PricePerKwh = plan.PricePerKwh,
            FixedMonthlyAmount = plan.FixedMonthlyAmount,
            Version = 1
        };
        db.PlanMonthlyPrices.Add(price);
        return price;
    }
}
