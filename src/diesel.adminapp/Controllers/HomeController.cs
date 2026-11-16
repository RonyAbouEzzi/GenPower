namespace DieselManagement.Web.Controllers;

public sealed class HomeController(DieselDbContext db) : BusinessController(db)
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var actor = await ActorAsync(ct);
        var orders = Orders(actor);
        var deliveries = Deliveries(actor);
        var invoices = Invoices(actor);
        var today = DateTime.UtcNow.Date;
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

        if (actor.IsOperator || actor.Role == Roles.Customer)
        {
            var pending = orders.Where(o => o.Status == OrderStates.Pending);
            pendingCount = await pending.CountAsync(ct);
            if (actor.IsOperator)
            {
                var oldest = await pending.MinAsync(o => (DateTime?)o.CreatedAt, ct);
                metrics.Add(new("Awaiting review", pendingCount.ToString("N0"), "i-plan",
                    Detail: oldest is DateTime created ? $"Oldest request {created:dd MMM HH:mm} UTC" : "Pending supplier approval"));

                var todayStates = await deliveries
                    .Where(d => d.ScheduledAt >= today && d.ScheduledAt < today.AddDays(1) && d.Status != "Cancelled")
                    .GroupBy(d => d.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToListAsync(ct);
                var activeToday = todayStates.Where(g => g.Status is "Assigned" or "In Transit" or "Arrived").Sum(g => g.Count);
                var completedToday = todayStates.Where(g => g.Status == "Delivered").Sum(g => g.Count);
                var failedToday = todayStates.Where(g => g.Status == "Failed").Sum(g => g.Count);
                var deliveryDetail = $"{activeToday} active · {completedToday} delivered";
                if (failedToday > 0) deliveryDetail += $" · {failedToday} failed";
                metrics.Add(new("Deliveries today", todayStates.Sum(g => g.Count).ToString("N0"), "i-truck", Detail: deliveryDetail));
            }
            else
            {
                metrics.Add(new("Orders placed", (await orders.CountAsync(ct)).ToString("N0"), "i-plan"));
                metrics.Add(new("Awaiting approval", pendingCount.ToString("N0"), "i-clock", Detail: "Pending supplier review"));
            }
        }

        if (actor.IsOperator || actor.Role == Roles.Warehouse)
        {
            var tankLabel = activeTanks.Count == 1 ? "tank" : "tanks";
            metrics.Add(new("Available diesel", Ui.Q(activeTanks.Sum(t => t.AvailableLitres)), "i-drop", "L",
                $"{activeTanks.Count} active {tankLabel} · {lowStock.Length} low"));
        }

        if (actor.IsOperator || actor.Role == Roles.Customer)
        {
            var open = invoices.Where(i => i.Total > i.CreditedAmount + i.PaidAmount);
            var balance = await open.SumAsync(i => i.Total - i.CreditedAmount - i.PaidAmount, ct);
            var count = await open.CountAsync(ct);
            metrics.Add(new("Outstanding balance", Ui.Money(balance), "i-wallet", "USD",
                count == 1 ? "1 open invoice" : $"{count} open invoices"));
        }
        else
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

        var recent = actor.IsOperator
            ? await orders.Where(o => o.Status == OrderStates.Pending).OrderBy(o => o.CreatedAt).Take(6).ToListAsync(ct)
            : await orders.OrderByDescending(o => o.CreatedAt).Take(6).ToListAsync(ct);
        var upcoming = await deliveries
            .Where(d => d.Status == "Assigned" || d.Status == "In Transit" || d.Status == "Arrived")
            .OrderBy(d => d.ScheduledAt).Take(6).ToListAsync(ct);
        var updates = await Notifications(actor).OrderByDescending(n => n.CreatedAt).Take(5).ToListAsync(ct);

        return View(new Dashboard(firstName, today, pendingCount, metrics, recent, upcoming,
            lowStock, updates, months.Select(m => m.ToString("MMM yy")).ToArray(), values));
    }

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
