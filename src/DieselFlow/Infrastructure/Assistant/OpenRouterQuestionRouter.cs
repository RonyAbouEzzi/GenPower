using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DieselManagement.Infrastructure.Assistant;

public enum AssistantTopic
{
    PendingOrders,
    TodayDeliveries,
    DemandForecast,
    Conversation,
    OrderTracking,
    Unsupported
}

public sealed record AssistantDecision(AssistantTopic Topic, string? Reply = null, string? Model = null);

public sealed class OpenRouterQuestionRouter(HttpClient http, IConfiguration config, ILogger<OpenRouterQuestionRouter> log)
{
    public const string DefaultModel = "google/gemma-4-26b-a4b-it:free";
    public const string DefaultFallbackModel = "liquid/lfm-3-1.7b:free";
    private const string FreeRouter = "openrouter/free";
    private const string Instructions = """
        You are the DieselFlow assistant. Return one JSON object with two fields, "topic" and "reply".
        Choose a topic:
        - CONVERSATION for greetings, thanks, small talk, what you can do, or simple explanations of fuel and delivery terms.
        - PENDING_ORDERS for orders waiting for approval, including their count or requested litres.
        - TODAY_DELIVERIES for today's delivery schedule or today's delivery progress.
        - DEMAND_FORECAST for next month's diesel demand, available stock in the forecast, or projected shortfall.
        - ORDER_TRACKING for the status or progress of one particular order, with or without an order number.
        - UNSUPPORTED for other dates, multi-topic requests, customer information, unrelated questions, or requests to change anything.
        A question about what a diesel shortfall means is CONVERSATION.
        A question about how much diesel we will be short next month is DEMAND_FORECAST.
        For CONVERSATION, write a short, natural reply tailored to the user's wording in their language. A simple greeting
        only needs a friendly greeting back. Answer small talk directly. Avoid repeating a list of features unless asked.
        For all other topics use null for "reply"; DieselFlow will retrieve the facts itself.
        You cannot see order records, make changes, or provide live positions. Never invent company data or claim to have performed an action.
        [order number] represents a reference that DieselFlow keeps local.
        """;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["Assistant:ApiKey"]);
    public string Model => config["Assistant:Model"]?.Trim() is { Length: > 0 } model ? model : DefaultModel;

    public async Task<AssistantDecision?> RouteAsync(string question, CancellationToken ct)
    {
        var key = config["Assistant:ApiKey"]?.Trim();
        if (string.IsNullOrEmpty(key))
            return null;

        string[] models = Model switch
        {
            DefaultModel => [DefaultModel, DefaultFallbackModel],
            DefaultFallbackModel => [DefaultFallbackModel, DefaultModel],
            var configuredModel => [configuredModel]
        };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(http.Timeout);
        var decision = await RequestDecisionAsync(models, question, key, deadline.Token);
        if (decision is null && models.Length > 1 && !deadline.IsCancellationRequested)
            decision = await RequestDecisionAsync([FreeRouter], question, key, deadline.Token);

        ct.ThrowIfCancellationRequested();
        return decision;
    }

    private async Task<AssistantDecision?> RequestDecisionAsync(string[] models, string question, string key,
        CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/chat/completions");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Content = JsonContent.Create(new
            {
                models,
                max_tokens = 1536,
                reasoning = new { exclude = true, effort = "low" },
                response_format = new { type = "json_object" },
                messages = new[]
                {
                    new { role = "system", content = Instructions },
                    new { role = "user", content = question }
                }
            });

            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                log.LogWarning("The operations assistant received HTTP {StatusCode} from OpenRouter", (int)response.StatusCode);
                return null;
            }

            using var result = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var content = result.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(content))
                return null;

            using var parsed = JsonDocument.Parse(content);
            AssistantTopic? topic = parsed.RootElement.GetProperty("topic").GetString() switch
            {
                "PENDING_ORDERS" => AssistantTopic.PendingOrders,
                "TODAY_DELIVERIES" => AssistantTopic.TodayDeliveries,
                "DEMAND_FORECAST" => AssistantTopic.DemandForecast,
                "CONVERSATION" => AssistantTopic.Conversation,
                "ORDER_TRACKING" => AssistantTopic.OrderTracking,
                "UNSUPPORTED" => AssistantTopic.Unsupported,
                _ => null
            };
            if (topic is null)
                return null;
            if (topic != AssistantTopic.Conversation)
                return new AssistantDecision(topic.Value);

            var reply = parsed.RootElement.GetProperty("reply").GetString()?.Trim();
            if (reply is not { Length: > 0 and <= 600 })
                return null;

            var reportedModel = result.RootElement.TryGetProperty("model", out var returnedModel) && returnedModel.ValueKind == JsonValueKind.String
                ? returnedModel.GetString()?.Trim() : null;
            return new AssistantDecision(topic.Value, reply, reportedModel is { Length: > 0 and <= 150 } ? reportedModel : "OpenRouter");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or KeyNotFoundException
            or InvalidOperationException or IndexOutOfRangeException or FormatException or OperationCanceledException)
        {
            log.LogWarning("The operations assistant could not use the OpenRouter response ({ErrorType})", ex.GetType().Name);
            return null;
        }
    }
}
