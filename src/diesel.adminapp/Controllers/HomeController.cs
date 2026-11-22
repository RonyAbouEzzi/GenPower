namespace DieselManagement.Web.Controllers;

public sealed class HomeController(DieselDbContext db) : BusinessController(db)
{
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken ct, int days = 1)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            var price = await Db.Set<DieselPrice>().AsNoTracking()
                .Where(p => p.IsCurrent)
                .Select(p => new PublicDieselPrice(p.PricePerLitre, p.DeliveryFee, p.UsdToLbp))
                .SingleOrDefaultAsync(ct);
            return View("Landing", price);
        }

        var actor = await ActorAsync(ct);
        var orders = Orders(actor);
        var deliveries = Deliveries(actor);
        var invoices = Invoices(actor);
        var today = DateTime.UtcNow.Date;
        var period = OperationsPeriod.Current(days);
        var displayName = await Db.Users.AsNoTracking()
            .Where(u => u.Id == actor.Id)
            .Select(u => u.DisplayName)
            .SingleAsync(ct);
        var firstName = displayName?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var activeTanks = await Db.Set<DieselTank>().AsNoTracking()
            .Where(t => t.IsActive && (actor.IsOperator || (actor.Role == Roles.Warehouse && t.WarehouseId == actor.WarehouseId)))
            .OrderBy(t => t.Name)
            .ToListAsync(ct);
        var lowStock = activeTanks.Where(t => t.AvailableLitres <= t.MinimumLitres).ToArray();
        var metrics = new List<Metric>();
        var pendingCount = 0;
        OperationsOverview? operations = null;

        if (actor.IsOperator || actor.Role == Roles.Customer)
        {
            pendingCount = await orders.CountAsync(o => o.Status == OrderStates.Pending, ct);
            var open = invoices.Where(i => i.Total > i.CreditedAmount + i.PaidAmount);
            var balance = await open.SumAsync(i => i.Total - i.CreditedAmount - i.PaidAmount, ct);
            var openCount = await open.CountAsync(ct);

            if (actor.IsOperator)
            {
                operations = await BuildOperationsAsync(period, orders, deliveries, invoices, activeTanks, metrics, pendingCount, ct);
                ViewData["PendingOrderCount"] = pendingCount;
            }
            else
            {
                metrics.Add(new("Orders placed", (await orders.CountAsync(ct)).ToString("N0"), "i-plan"));
                metrics.Add(new("Awaiting approval", pendingCount.ToString("N0"), "i-clock", Detail: "Pending supplier review"));
            }
            metrics.Add(new("Outstanding balance", actor.IsOperator ? InUsd(balance) : Ui.Money(balance), "i-invoice",
                actor.IsOperator ? "" : "USD", CountLabel(openCount, "open invoice")));
        }

        if (actor.Role == Roles.Warehouse)
        {
            var tankLabel = activeTanks.Count == 1 ? "tank" : "tanks";
            metrics.Add(new("Available diesel", Ui.Q(activeTanks.Sum(t => t.AvailableLitres)), "i-drop", "L",
                $"{activeTanks.Count} active {tankLabel} · {lowStock.Length} low"));
        }

        if (!actor.IsOperator && actor.Role != Roles.Customer)
        {
            metrics.Add(new("Assigned deliveries", (await deliveries.CountAsync(d => d.Status == "Assigned", ct)).ToString("N0"), "i-truck"));
            metrics.Add(new("Completed deliveries", (await deliveries.CountAsync(d => d.Status == "Delivered", ct)).ToString("N0"), "i-check"));
        }

        var firstMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-4);
        var nextMonth = firstMonth.AddMonths(5);
        var months = Enumerable.Range(0, 5).Select(firstMonth.AddMonths).ToArray();
        var values = new decimal[months.Length];
        if (actor.IsOperator)
        {
            var byMonth = await deliveries
                .Where(d => d.Status == "Delivered" && d.CompletedAt >= firstMonth && d.CompletedAt < nextMonth)
                .GroupBy(d => new { d.CompletedAt!.Value.Year, d.CompletedAt.Value.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Litres = g.Sum(d => d.DeliveredLitres) })
                .ToListAsync(ct);
            values = months.Select(m => byMonth.FirstOrDefault(g => g.Year == m.Year && g.Month == m.Month)?.Litres ?? 0m).ToArray();
        }
        else if (actor.Role == Roles.Customer)
        {
            var byMonth = await invoices.Where(i => i.CreatedAt >= firstMonth && i.CreatedAt < nextMonth)
                .GroupBy(i => new { i.CreatedAt.Year, i.CreatedAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, NetSales = g.Sum(i => i.Total - i.CreditedAmount) })
                .ToListAsync(ct);
            values = months.Select(m => byMonth.FirstOrDefault(g => g.Year == m.Year && g.Month == m.Month)?.NetSales ?? 0m).ToArray();
        }

        var recent = await orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Take(6).ToListAsync(ct);
        var upcoming = await deliveries
            .Where(d => d.Status == "Assigned" || d.Status == "In Transit" || d.Status == "Arrived")
            .OrderBy(d => d.ScheduledAt).Take(6).ToListAsync(ct);
        var updates = await Notifications(actor).OrderByDescending(n => n.CreatedAt).Take(5).ToListAsync(ct);

        ViewData["HasUnreadNotifications"] = updates.Any(n => !n.IsRead);
        return View(new Dashboard(firstName, period.Today, pendingCount, metrics, recent, upcoming,
            lowStock, updates, months.Select(m => m.ToString("MMM yy")).ToArray(), values, operations));
    }

    private async Task<OperationsOverview> BuildOperationsAsync(OperationsPeriod period,
        IQueryable<DieselOrder> orders, IQueryable<Delivery> deliveries, IQueryable<Invoice> invoices,
        IReadOnlyList<DieselTank> tanks, List<Metric> metrics, int pending, CancellationToken ct)
    {
        var start = period.StartUtc;
        var end = period.EndUtc;
        var historyStart = start < period.TrendStartUtc ? start : period.TrendStartUtc;
        var created = await orders.Where(o => o.CreatedAt >= historyStart && o.CreatedAt < end)
            .Select(o => new DailyValue(o.CreatedAt, 1)).ToListAsync(ct);
        var completed = await deliveries
            .Where(d => d.Status == "Delivered" && d.CompletedAt >= historyStart && d.CompletedAt < end)
            .Select(d => new DailyValue(d.CompletedAt!.Value, d.DeliveredLitres)).ToListAsync(ct);
        var issued = await invoices.Where(i => i.CreatedAt >= historyStart && i.CreatedAt < end)
            .Select(i => new DailyValue(i.CreatedAt, i.Total - i.CreditedAmount)).ToListAsync(ct);
        var deliveryWindow = completed.Where(d => d.Date >= start).ToArray();
        var invoiceWindow = issued.Where(i => i.Date >= start).ToArray();

        metrics.Add(new("Total orders", created.Count(o => o.Date >= start).ToString("N0"), "i-plan",
            Detail: $"{pending:N0} awaiting approval", Trend: Trend(period, created)));
        metrics.Add(new("Delivered volume", Ui.Q(deliveryWindow.Sum(d => d.Value)), "i-drop", "L",
            CountLabel(deliveryWindow.Length, "completed delivery", "completed deliveries"), Trend(period, completed)));
        metrics.Add(new("Invoiced revenue", InUsd(invoiceWindow.Sum(i => i.Value)), "i-wallet",
            Detail: CountLabel(invoiceWindow.Length, "issued invoice"), Trend: Trend(period, issued)));

        var activeDispatch = await deliveries.Where(d => d.ScheduledAt >= start && d.ScheduledAt < end)
            .GroupBy(d => d.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var dispatch = new DispatchSummary(
            activeDispatch.Where(g => g.Status == "Assigned").Sum(g => g.Count),
            activeDispatch.Where(g => g.Status is "In Transit" or "Arrived").Sum(g => g.Count),
            deliveryWindow.Length);
        var warehouses = await Db.Set<Warehouse>().AsNoTracking().Where(w => w.IsActive)
            .OrderBy(w => w.Name).Select(w => new { w.Id, w.Name }).ToListAsync(ct);
        var byDepot = tanks.ToLookup(t => t.WarehouseId);
        var depots = warehouses.Select(w => new DepotStock(w.Name,
            byDepot[w.Id].Sum(t => t.CurrentLitres), byDepot[w.Id].Sum(t => t.CapacityLitres))).ToArray();
        return new OperationsOverview(period.Days, dispatch, depots);
    }

    private sealed record DailyValue(DateTime Date, decimal Value);

    private static decimal[] Trend(OperationsPeriod period, IEnumerable<DailyValue> values)
    {
        var days = values.Where(v => v.Date >= period.TrendStartUtc)
            .GroupBy(v => OperationsPeriod.LocalDay(v.Date)).ToDictionary(g => g.Key, g => g.Sum(v => v.Value));
        return Enumerable.Range(-6, 7).Select(day => days.GetValueOrDefault(period.Today.AddDays(day))).ToArray();
    }

    private static string InUsd(decimal amount) => $"${Ui.Money(amount)}";
    private static string CountLabel(int count, string singular, string? plural = null) =>
        $"{count:N0} {(count == 1 ? singular : plural ?? singular + "s")}";

    [AllowAnonymous]
    public IActionResult Error()
    {
        Response.StatusCode = 500;
        ViewData["Title"] = "Something went wrong";
        ViewData["Message"] = "The operation could not be completed. Please try again. Reference: " + HttpContext.TraceIdentifier;
        return View("~/Views/Shared/Problem.cshtml");
    }

    [AllowAnonymous]
    public IActionResult Problem(int code)
    {
        Response.StatusCode = code;
        ViewData["Title"] = code == 404 ? "Page not found" : "Request could not be completed";
        ViewData["Message"] = code == 429 ? "Too many attempts. Please wait one minute and try again." : "Check the address or return to your dashboard.";
        return View("~/Views/Shared/Problem.cshtml");
    }

    [AllowAnonymous]
    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        ViewData["Title"] = "Access restricted";
        ViewData["Message"] = "Your account does not have permission to open this page.";
        return View("~/Views/Shared/Problem.cshtml");
    }

    public async Task<IActionResult> Notifications(CancellationToken ct) =>
        View(await Notifications(await ActorAsync(ct)).OrderByDescending(n => n.CreatedAt).Take(100).ToListAsync(ct));
}
