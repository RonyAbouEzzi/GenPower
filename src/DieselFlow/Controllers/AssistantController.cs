using DieselManagement.Infrastructure.Assistant;
using DieselManagement.Web.Reporting;
using Microsoft.AspNetCore.RateLimiting;
using System.Text.RegularExpressions;

namespace DieselManagement.Web.Controllers;

[Authorize(Roles = Roles.Operators)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssistantController(DieselDbContext db, OpenRouterQuestionRouter router, ReportReader reports) : Controller
{
    private const int RecordLimit = 10;
    private static readonly Regex OrderReference = new(@"\bORD-[0-9]{1,19}\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly HashSet<string> Greetings = new(StringComparer.OrdinalIgnoreCase)
        { "hi", "hello", "hey", "hi there", "hello there", "good morning", "good afternoon", "good evening" };
    private static readonly HashSet<string> TrackingQuestions = new(StringComparer.OrdinalIgnoreCase)
    {
        "where is my order", "where's my order", "where is the order", "where is order", "where is",
        "track my order", "track the order", "track order", "track",
        "order status", "status of my order", "status of order", "what is my order status",
        "what is the status of my order", "what is the status of order"
    };
    private const string TrackingPrompt = "What’s your order number? It looks like ORD-000123.";
    private const string Topics = "I can track an order, check pending orders or today’s deliveries, and show next month’s fuel forecast.";
    private const string PendingOrdersPrompt = "Which orders are waiting for approval?";
    private const string TodayDeliveriesPrompt = "What deliveries are scheduled today?";
    private const string DemandForecastPrompt = "What is the projected diesel shortfall next month?";
    private static readonly string[] Prompts =
    [
        "Where is my order?",
        PendingOrdersPrompt,
        TodayDeliveriesPrompt,
        DemandForecastPrompt
    ];
    private static readonly Dictionary<string, AssistantTopic> LocalQuestions = new(StringComparer.OrdinalIgnoreCase)
    {
        [PendingOrdersPrompt.TrimEnd('?')] = AssistantTopic.PendingOrders,
        ["How many orders are awaiting approval"] = AssistantTopic.PendingOrders,
        ["Pending orders"] = AssistantTopic.PendingOrders,
        [TodayDeliveriesPrompt.TrimEnd('?')] = AssistantTopic.TodayDeliveries,
        ["Today's deliveries"] = AssistantTopic.TodayDeliveries,
        [DemandForecastPrompt.TrimEnd('?')] = AssistantTopic.DemandForecast,
        ["Next month's diesel forecast"] = AssistantTopic.DemandForecast
    };

    [HttpGet]
    public IActionResult Index()
    {
        ViewData["OpenAssistantChat"] = true;
        return View(new AssistantPage(router.IsConfigured, router.Model));
    }

    [HttpPost, EnableRateLimiting("assistant")]
    public async Task<IActionResult> Index(string? question, string? example, CancellationToken ct) =>
        View(await AnswerAsync(question, example, ct));

    [HttpPost, EnableRateLimiting("assistant")]
    public async Task<IActionResult> Ask([FromForm] string? question, CancellationToken ct) =>
        Json(await AnswerAsync(question, null, ct));

    private async Task<AssistantPage> AnswerAsync(string? question, string? example, CancellationToken ct)
    {
        if (example is not null && Prompts.Contains(example, StringComparer.Ordinal))
            question = example;

        question = question?.Trim();
        var page = new AssistantPage(router.IsConfigured, router.Model, question);
        if (string.IsNullOrEmpty(question) || question.Length > AssistantPage.MaxQuestionLength)
            return page with { Question = null, Error = $"Enter a question with 1 to {AssistantPage.MaxQuestionLength} characters." };

        var orderNumbers = OrderReference.Matches(question)
            .Select(match => "ORD-" + match.Value[4..].PadLeft(6, '0')).Distinct().ToArray();
        var wording = OrderReference.Replace(question, "").Trim().TrimEnd('?', '!', '.', ':').TrimEnd();
        if (orderNumbers.Length == 0 && Greetings.Contains(wording))
            return page with { Answer = new AssistantAnswer($"Hi! {Topics}") };

        if (TrackingQuestions.Contains(wording) || (wording.Length == 0 && orderNumbers.Length > 0))
            return page with { Answer = await TrackOrderAsync(orderNumbers, ct) };

        var decision = orderNumbers.Length == 0 && LocalQuestions.TryGetValue(wording, out var localTopic)
            ? new AssistantDecision(localTopic)
            : await router.RouteAsync(OrderReference.Replace(question, "[order number]"), ct);
        return decision?.Topic switch
        {
            AssistantTopic.PendingOrders => page with { Answer = await PendingOrdersAsync(ct) },
            AssistantTopic.TodayDeliveries => page with { Answer = await TodayDeliveriesAsync(ct) },
            AssistantTopic.DemandForecast => page with { Answer = await ForecastAsync(ct) },
            AssistantTopic.Conversation when decision.Reply is { } reply =>
                page with { Answer = new AssistantAnswer(reply, GeneratedBy: decision.Model) },
            AssistantTopic.OrderTracking => page with { Answer = await TrackOrderAsync(orderNumbers, ct) },
            AssistantTopic.Unsupported => page with { Error = Topics },
            _ => page with { Error = page.IsConfigured ? $"The AI reply is temporarily unavailable. {Topics}" : Topics }
        };
    }

    public static IReadOnlyList<string> ExampleQuestions { get; } = Array.AsReadOnly(Prompts);

    private async Task<AssistantAnswer> TrackOrderAsync(string[] orderNumbers, CancellationToken ct)
    {
        if (orderNumbers.Length == 0)
            return new AssistantAnswer(TrackingPrompt);
        if (orderNumbers.Length > 1)
            return new AssistantAnswer("Send one order number at a time, for example ORD-000123.");

        var number = orderNumbers[0];
        var order = await db.Set<DieselOrder>().AsNoTracking().Where(item => item.Number == number)
            .Select(item => new { item.Id, item.Number, item.Status, item.DeliveredLitres })
            .SingleOrDefaultAsync(ct);
        if (order is null)
            return new AssistantAnswer($"I couldn’t find {number}. Check the order number and try again.");

        var latestDelivery = await db.Set<Delivery>().AsNoTracking().Where(delivery => delivery.OrderId == order.Id)
            .OrderByDescending(delivery => delivery.CreatedAt).ThenByDescending(delivery => delivery.Id)
            .Select(delivery => new { delivery.Status, delivery.ScheduledAt, delivery.CompletedAt })
            .FirstOrDefaultAsync(ct);

        var summary = $"Order {order.Number} is currently {order.Status}.";
        if (order.DeliveredLitres > 0)
            summary += $" Delivered so far: {Ui.Q(order.DeliveredLitres)} L.";

        string? deliveryNote = null;
        if (latestDelivery is not null)
        {
            deliveryNote = $"Latest delivery status: {latestDelivery.Status}.";
            if (latestDelivery.CompletedAt is null)
                deliveryNote += $" Scheduled for {latestDelivery.ScheduledAt:dd MMM yyyy, HH:mm} UTC.";
        }

        return new AssistantAnswer(summary, "Open order", Url.Action("Details", "Orders", new { id = order.Id }),
            Note: deliveryNote);
    }

    private async Task<AssistantAnswer> PendingOrdersAsync(CancellationToken ct)
    {
        var pending = db.Set<DieselOrder>().AsNoTracking().Where(order => order.Status == OrderStates.Pending);
        var summary = await pending.GroupBy(order => order.Status).Select(group => new
        {
            Count = group.Count(),
            Litres = group.Sum(order => order.RequestedLitres)
        }).SingleOrDefaultAsync(ct);
        var recent = await pending.OrderByDescending(order => order.CreatedAt).ThenBy(order => order.Id).Take(RecordLimit)
            .Select(order => new { order.Id, order.Number, order.Status, order.RequestedLitres }).ToListAsync(ct);

        return new AssistantAnswer(
            summary is null ? "No orders are waiting for approval."
                : $"{summary.Count} pending order(s) request {Ui.Q(summary.Litres)} L in total.",
            "Open pending orders", Url.Action("Index", "Orders", new { status = OrderStates.Pending })!,
            recent.Select(order => new AssistantRecord(order.Number, order.Status, order.RequestedLitres,
                Url.Action("Details", "Orders", new { id = order.Id }))).ToArray(),
            summary?.Count > RecordLimit ? $"Showing the {RecordLimit} most recent orders." : null);
    }

    private async Task<AssistantAnswer> TodayDeliveriesAsync(CancellationToken ct)
    {
        var period = OperationsPeriod.Current(1);
        var start = period.StartUtc;
        var end = period.EndUtc;
        var today = from delivery in db.Set<Delivery>().AsNoTracking()
                    join order in db.Set<DieselOrder>().AsNoTracking() on delivery.OrderId equals order.Id
                    where delivery.ScheduledAt >= start && delivery.ScheduledAt < end
                    select new { delivery.Id, delivery.ScheduledAt, delivery.Status, delivery.PlannedLitres,
                        delivery.DeliveredLitres, order.Number };
        var count = await today.CountAsync(ct);
        var scheduled = await today.OrderBy(delivery => delivery.ScheduledAt).ThenBy(delivery => delivery.Id)
            .Take(RecordLimit).ToListAsync(ct);
        return new AssistantAnswer(
            count == 0 ? $"No deliveries are scheduled for {period.Today:dd MMM} (Beirut time)."
                : $"{count} delivery stop(s) on the schedule for {period.Today:dd MMM} (Beirut time).",
            "Open today’s deliveries", Url.Action("Index", "Deliveries", new { days = 1 })!,
            scheduled.Select(delivery => new AssistantRecord(delivery.Number, delivery.Status,
                delivery.Status == OrderStates.Delivered ? delivery.DeliveredLitres : delivery.PlannedLitres,
                Url.Action("Details", "Deliveries", new { id = delivery.Id }))).ToArray(),
            count > RecordLimit ? $"Showing the first {RecordLimit} scheduled stops." : null);
    }

    private async Task<AssistantAnswer> ForecastAsync(CancellationToken ct)
    {
        var report = await reports.ReadAsync(null, null, ReportReader.DemandForecastKind, null, null, ct);
        var plan = report.DemandPlan!;
        var nextMonth = plan.PlanningMonths.FirstOrDefault();
        var summary = nextMonth is null
            ? $"No forecast is available from actual deliveries. {Ui.Q(plan.AvailableLitres)} L are currently available."
            : $"For {nextMonth.Month:MMMM yyyy}, the forecast is {Ui.Q(nextMonth.Litres)} L. "
                + $"With {Ui.Q(plan.AvailableLitres)} L available, the projected shortfall is {Ui.Q(plan.ShortfallFor(nextMonth))} L.";

        return new AssistantAnswer(summary, "Open demand forecast",
            Url.Action("Index", "Reports", new { kind = ReportReader.DemandForecastKind })!,
            Note: $"{plan.Forecast.Source}. {plan.Forecast.Note}");
    }
}
