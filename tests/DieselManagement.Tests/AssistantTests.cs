using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DieselManagement.Infrastructure.Assistant;
using DieselManagement.Web.Controllers;
using DieselManagement.Web.Models;
using Microsoft.AspNetCore.Mvc;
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
            var models = body.RootElement.GetProperty("models");
            Assert.Equal("test/model", models[0].GetString());
            Assert.Equal(1, models.GetArrayLength());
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
        }), model: "test/model");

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

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Default_models_fall_back_to_free_router_on_unusable_response(HttpStatusCode firstStatus)
    {
        var sentModels = new List<string?[]>();
        var router = Router(new Stub(async request =>
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            sentModels.Add(body.RootElement.GetProperty("models").EnumerateArray().Select(model => model.GetString()).ToArray());
            var content = sentModels.Count == 1 ? "" : """{"topic":"CONVERSATION","reply":"A shortfall means there is less fuel than needed."}""";
            return new HttpResponseMessage(sentModels.Count == 1 ? firstStatus : HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { model = "test/free", choices = new[] { new { message = new { content } } } })
            };
        }));

        var decision = await router.RouteAsync("What does shortfall mean?", CancellationToken.None);

        Assert.Collection(sentModels,
            primary => Assert.Equal(new[] { OpenRouterQuestionRouter.DefaultModel, OpenRouterQuestionRouter.DefaultFallbackModel }, primary),
            fallback => Assert.Equal(new[] { "openrouter/free" }, fallback));
        Assert.Equal("test/free", Assert.IsType<AssistantDecision>(decision).Model);
    }

    [Fact]
    public async Task Greeting_is_answered_locally_when_a_provider_is_configured()
    {
        var router = Router(new Stub(_ => throw new Xunit.Sdk.XunitException("Unexpected request")));
        var controller = new AssistantController(null!, router, null!);

        var result = Assert.IsType<JsonResult>(await controller.Ask(" Hi! ", CancellationToken.None));
        var page = Assert.IsType<AssistantPage>(result.Value);
        Assert.StartsWith("Hi!", page.Answer?.Summary);
        Assert.Null(page.Answer?.GeneratedBy);
        Assert.Null(page.Error);
    }

    [Fact]
    public async Task Provider_failure_offers_local_questions()
    {
        var router = Router(new Stub(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests))));
        var controller = new AssistantController(null!, router, null!);

        var result = Assert.IsType<JsonResult>(await controller.Ask("How are you?", CancellationToken.None));
        var page = Assert.IsType<AssistantPage>(result.Value);
        Assert.Null(page.Answer);
        Assert.Contains("temporarily unavailable", page.Error);
        Assert.Contains("track an order", page.Error);
    }

    private static OpenRouterQuestionRouter Router(HttpMessageHandler handler, string? key = "sample-test-token", string? model = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Assistant:ApiKey"] = key, ["Assistant:Model"] = model }).Build();
        return new(new HttpClient(handler), config, NullLogger<OpenRouterQuestionRouter>.Instance);
    }

    private sealed class Stub(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request);
    }
}
