using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DieselManagement.Infrastructure.Assistant;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DieselManagement.Tests;

public sealed class AssistantTests
{
    [Theory]
    [InlineData("PENDING_ORDERS", AssistantTopic.PendingOrders)]
    [InlineData("TODAY_DELIVERIES", AssistantTopic.TodayDeliveries)]
    [InlineData("DEMAND_FORECAST", AssistantTopic.DemandForecast)]
    [InlineData("CONVERSATION", AssistantTopic.Conversation)]
    [InlineData("ORDER_TRACKING", AssistantTopic.OrderTracking)]
    [InlineData("UNSUPPORTED", AssistantTopic.Unsupported)]
    [InlineData("APPROVE_ORDER", null)]
    [InlineData("PENDING_ORDERS: ORD-123", null)]
    public async Task Router_only_accepts_known_labels(string label, AssistantTopic? expected)
    {
        const string question = "Which orders are waiting for approval?";
        var router = Router(new Stub(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("openrouter.ai", request.RequestUri!.Host);
            Assert.Equal("Bearer sample-test-token", request.Headers.Authorization?.ToString());

            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(OpenRouterQuestionRouter.DefaultModel, body.RootElement.GetProperty("model").GetString());
            Assert.Equal("json_object", body.RootElement.GetProperty("response_format").GetProperty("type").GetString());
            var messages = body.RootElement.GetProperty("messages");
            Assert.Equal(2, messages.GetArrayLength());
            Assert.Equal("user", messages[1].GetProperty("role").GetString());
            Assert.Equal(question, messages[1].GetProperty("content").GetString());

            var content = JsonSerializer.Serialize(new { topic = label, reply = "Hello! What are you checking today?" });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { model = "test/model", choices = new[] { new { message = new { content } } } })
            };
        }));

        var decision = await router.RouteAsync(question, CancellationToken.None);
        Assert.Equal(expected, decision?.Topic);
        if (expected == AssistantTopic.Conversation)
        {
            Assert.Equal("Hello! What are you checking today?", decision!.Reply);
            Assert.Equal("test/model", decision.Model);
        }
        else
        {
            Assert.Null(decision?.Reply);
        }
    }

    [Theory]
    [InlineData("""{"topic":"CONVERSATION","reply":null}""")]
    [InlineData("""{"topic":"CONVERSATION","reply":"  "}""")]
    [InlineData("CONVERSATION")]
    public async Task Missing_conversational_text_is_not_presented_as_Ai(string content)
    {
        var router = Router(new Stub(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { choices = new[] { new { message = new { content } } } })
        })));

        Assert.Null(await router.RouteAsync("How are you?", CancellationToken.None));
    }

    [Fact]
    public async Task Missing_key_makes_no_external_request()
    {
        var router = Router(new Stub(_ => throw new Xunit.Sdk.XunitException("Unexpected request")), key: null);

        Assert.False(router.IsConfigured);
        Assert.Null(await router.RouteAsync("What deliveries are scheduled today?", CancellationToken.None));
    }

    [Fact]
    public async Task Unavailable_provider_returns_no_topic()
    {
        var router = Router(new Stub(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests))));

        Assert.Null(await router.RouteAsync("What is the projected shortfall?", CancellationToken.None));
    }

    private static OpenRouterQuestionRouter Router(HttpMessageHandler handler, string? key = "sample-test-token")
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Assistant:ApiKey"] = key }).Build();
        return new(new HttpClient(handler), config, NullLogger<OpenRouterQuestionRouter>.Instance);
    }

    private sealed class Stub(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request);
    }
}
