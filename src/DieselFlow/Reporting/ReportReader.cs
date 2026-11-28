using DieselManagement.Application.Abstractions;
namespace DieselManagement.Web.Reporting;
public sealed class ReportReader(DieselDbContext db,IDemandForecaster forecast)
{
    public const string DemandForecastKind = "Demand forecast";
    public static readonly string[] Kinds=["Monthly sales","Daily sales","Revenue","Profit estimate","Inventory","Stock movements","Customer purchases","Pending orders","Delivery performance","Outstanding payments",DemandForecastKind];
    public async Task<ReportPage> ReadAsync(DateTime? from,DateTime? to,string? kind,string? customer,string? status,CancellationToken ct,bool demoForecast=false)
    {
        kind = Kinds.Contains(kind) ? kind! : Kinds[0];
        var today = DateTime.UtcNow.Date;
        if (kind == DemandForecastKind)
        {
            var plan = await ReadDemandPlanAsync(today, demoForecast, ct);
            return new(today.AddMonths(-6), today, kind, null, null, [], plan);
        }

        var start = (from ?? today.AddMonths(-6)).Date;
        var finish = (to ?? today).Date;
        if (finish < start || finish > start.AddYears(3))
            throw new RuleException("Choose a date range of up to three years, with the end after the start.");
        var end = finish.AddDays(1);
        var rows = new List<ReportRow>();
        var invoices=db.Set<Invoice>().AsNoTracking().Where(i=>i.CreatedAt>=start&&i.CreatedAt<end);var orders=db.Set<DieselOrder>().AsNoTracking().Where(o=>o.CreatedAt>=start&&o.CreatedAt<end);
        if(!string.IsNullOrWhiteSpace(customer)){invoices=invoices.Where(i=>i.CustomerId==customer);orders=orders.Where(o=>o.CustomerId==customer);}if(!string.IsNullOrWhiteSpace(status)){invoices=invoices.Where(i=>i.Status==status);orders=orders.Where(o=>o.Status==status);}
        switch(kind){
        case "Inventory":foreach(var t in await db.Set<DieselTank>().AsNoTracking().OrderBy(t=>t.Name).ToListAsync(ct))rows.Add(new(DateTime.UtcNow.ToString("yyyy-MM-dd"),t.Name,"Current tank snapshot",t.IsActive?"Active":"Inactive",t.AvailableLitres,0,0,t.ReservedLitres,t.CurrentLitres*t.AverageCostPerLitre));break;
        case "Stock movements":var movement=db.Set<InventoryMovement>().AsNoTracking().Where(m=>m.CreatedAt>=start&&m.CreatedAt<end);if(!string.IsNullOrEmpty(status))movement=movement.Where(m=>m.Type==status);foreach(var m in await movement.OrderByDescending(m=>m.CreatedAt).Take(10000).ToListAsync(ct))rows.Add(new(m.CreatedAt.ToString("yyyy-MM-dd"),m.TankId,m.EmployeeId,m.Type,m.QuantityLitres,0,0,m.BalanceAfter,(m.UnitCost??0)*m.QuantityLitres));break;
        case "Pending orders":foreach(var o in await orders.Where(o=>o.Status==OrderStates.Pending).OrderBy(o=>o.CreatedAt).Take(10000).ToListAsync(ct))rows.Add(new(o.CreatedAt.ToString("yyyy-MM-dd"),o.Number,o.CustomerName,o.Status,o.RequestedLitres,o.Total,0,0,0));break;
        case "Delivery performance":var delivery=from d in db.Set<Delivery>().AsNoTracking() join o in db.Set<DieselOrder>() on d.OrderId equals o.Id where d.ScheduledAt>=start&&d.ScheduledAt<end&&(customer==null||o.CustomerId==customer)&&(status==null||d.Status==status) select new{d,o.Number,o.CustomerName};foreach(var x in await delivery.OrderBy(x=>x.d.ScheduledAt).Take(10000).ToListAsync(ct))rows.Add(new(x.d.ScheduledAt.ToString("yyyy-MM-dd"),x.Number,x.CustomerName,x.d.Status,x.d.DeliveredLitres,0,0,x.d.PlannedLitres-x.d.DeliveredLitres,x.d.DeliveredLitres*x.d.UnitCostSnapshot));break;
        case "Revenue":var pay=db.Set<Payment>().AsNoTracking().Where(p=>p.CreatedAt>=start&&p.CreatedAt<end&&(customer==null||p.CustomerId==customer)&&(status==null||p.Outcome==status));foreach(var p in await pay.OrderByDescending(p=>p.CreatedAt).Take(10000).ToListAsync(ct))rows.Add(new(p.CreatedAt.ToString("yyyy-MM-dd"),p.AttemptId,p.CustomerId,p.Outcome,0,0,p.Outcome=="Success"?(p.Kind=="Refund"?-p.Amount:p.Amount):0,0,0));break;
        default:
            var data=await(from i in invoices join d in db.Set<Delivery>() on i.DeliveryId equals d.Id select new{i,d.UnitCostSnapshot}).Take(10000).ToListAsync(ct);
            if(kind=="Outstanding payments")data=data.Where(x=>x.i.BalanceDue>0).ToList();
            if(kind=="Monthly sales"||kind=="Daily sales"){foreach(var g in data.GroupBy(x=>x.i.CreatedAt.ToString(kind=="Monthly sales"?"yyyy-MM":"yyyy-MM-dd")).OrderBy(g=>g.Key))rows.Add(new(g.Key,"Delivered sales","All filtered customers","Issued",g.Sum(x=>x.i.QuantityLitres),g.Sum(x=>x.i.Total-x.i.CreditedAmount),g.Sum(x=>x.i.PaidAmount),g.Sum(x=>x.i.BalanceDue),g.Sum(x=>x.i.QuantityLitres*x.UnitCostSnapshot)));}
            else foreach(var x in data.OrderByDescending(x=>x.i.CreatedAt))rows.Add(new(x.i.CreatedAt.ToString("yyyy-MM-dd"),x.i.Number,x.i.CustomerName,x.i.Status,x.i.QuantityLitres,x.i.Total-x.i.CreditedAmount,x.i.PaidAmount,x.i.BalanceDue,x.i.QuantityLitres*x.UnitCostSnapshot));break;
        }
        return new(start,finish,kind,customer,status,rows);
    }

    private async Task<DemandPlan> ReadDemandPlanAsync(DateTime today, bool useDemo, CancellationToken ct)
    {
        var currentMonth = new DateTime(today.Year, today.Month, 1);
        IReadOnlyList<ForecastPoint> history;
        if (useDemo)
        {
            decimal[] demoLitres = [950, 1050, 1150, 1400, 1500, 1600];
            history = demoLitres.Select((litres, index) =>
                new ForecastPoint(currentMonth.AddMonths(index - demoLitres.Length), litres)).ToArray();
        }
        else
        {
            var cutoff = currentMonth.AddYears(-5);
            var deliveries = await db.Set<Delivery>().AsNoTracking()
                .Where(delivery => delivery.CompletedAt >= cutoff && delivery.CompletedAt < currentMonth
                    && delivery.DeliveredLitres > 0)
                .Select(delivery => new { Date = delivery.CompletedAt!.Value, delivery.DeliveredLitres })
                .ToListAsync(ct);
            var totals = deliveries
                .GroupBy(delivery => new DateTime(delivery.Date.Year, delivery.Date.Month, 1))
                .ToDictionary(group => group.Key, group => group.Sum(delivery => delivery.DeliveredLitres));
            var firstMonth = totals.Count == 0 ? currentMonth : totals.Keys.Min();
            var monthlyHistory = new List<ForecastPoint>();
            for (var month = firstMonth; month < currentMonth; month = month.AddMonths(1))
                monthlyHistory.Add(new ForecastPoint(month, totals.GetValueOrDefault(month)));
            history = monthlyHistory;
        }

        // The first prediction covers the current calendar month. Plan for the three months after it.
        var prediction = await forecast.ForecastAsync(history, 4, ct);
        var available = useDemo ? 1200m : await db.Set<DieselTank>()
            .Where(tank => tank.IsActive)
            .SumAsync(tank => tank.CurrentLitres - tank.ReservedLitres, ct);
        return new DemandPlan(prediction, currentMonth.AddMonths(1), available, useDemo);
    }
}
