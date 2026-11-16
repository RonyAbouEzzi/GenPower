using System.Net;
using System.Net.Http.Json;
using DieselManagement.Application.Abstractions;
using DieselManagement.Infrastructure.Forecasting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
namespace DieselManagement.Tests;
public sealed class ForecastTests
{
    private static ForecastPoint[] History=>Enumerable.Range(0,6).Select(i=>new ForecastPoint(new DateTime(2026,i+1,1),1000+i*100)).ToArray();
    [Fact]public async Task Successful_external_response_is_used_and_authenticated(){string? authorization=null;string? body=null;var handler=new Stub(async r=>{authorization=r.Headers.Authorization?.ToString();body=await r.Content!.ReadAsStringAsync();return new HttpResponseMessage(HttpStatusCode.OK){Content=JsonContent.Create(new{mean=new[]{1700,1800,1900}})};});var result=await Service(handler,true).ForecastAsync(History,3,CancellationToken.None);Assert.True(result.External);Assert.Equal("Bearer test-token",authorization);Assert.Contains("\"freq\":\"MS\"",body);Assert.Equal(1900,result.Forecast[^1].Litres);}
    [Fact]public async Task Failure_has_an_explicit_statistical_fallback(){var result=await Service(new Stub(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))),true).ForecastAsync(History,3,CancellationToken.None);Assert.False(result.External);Assert.Equal("Local planning estimate",result.Source);Assert.Equal(3,result.Forecast.Count);Assert.Contains("not external AI",result.Note);}
    [Fact]public async Task Missing_key_avoids_external_requests(){var result=await Service(new Stub(_=>throw new InvalidOperationException("Must not call API")),false).ForecastAsync(History,3,CancellationToken.None);Assert.False(result.External);Assert.Contains("No forecasting API key",result.Note);}
    [Fact]public async Task Insufficient_history_does_not_fabricate_a_forecast(){var result=await Service(new Stub(_=>throw new InvalidOperationException()),true).ForecastAsync(History.Take(3).ToArray(),3,CancellationToken.None);Assert.Empty(result.Forecast);Assert.Equal("Insufficient history",result.Source);}
    [Fact]public async Task Invalid_external_payload_uses_the_labeled_fallback(){var result=await Service(new Stub(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=JsonContent.Create(new{unexpected="data"})})),true).ForecastAsync(History,3,CancellationToken.None);Assert.False(result.External);Assert.Equal(3,result.Forecast.Count);}
    private static TimeGptForecaster Service(HttpMessageHandler handler,bool key)=>new(new HttpClient(handler),new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Forecast:ApiKey",key?"test-token":null}}).Build(),NullLogger<TimeGptForecaster>.Instance);
    private sealed class Stub(Func<HttpRequestMessage,Task<HttpResponseMessage>> send):HttpMessageHandler{protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>send(request);}
}
