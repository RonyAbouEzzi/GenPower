using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DieselManagement.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace DieselManagement.Infrastructure.Forecasting;
public sealed class TimeGptForecaster(HttpClient http,IConfiguration config,ILogger<TimeGptForecaster> log):IDemandForecaster
{
    public async Task<DemandForecast> ForecastAsync(IReadOnlyList<ForecastPoint> history,int horizon,CancellationToken ct)
    {
        horizon=Math.Clamp(horizon,1,6);if(history.Count<6)return new(history,[],"Insufficient history","At least six complete months of delivered sales are required. No prediction has been fabricated.",false);
        var key=config["Forecast:ApiKey"];var note="No forecasting API key is configured.";
        if(!string.IsNullOrWhiteSpace(key))try{
            using var request=new HttpRequestMessage(HttpMethod.Post,"https://api.nixtla.io/v2/forecast");request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
            request.Content=JsonContent.Create(new{series=new{sizes=new[]{history.Count},y=history.Select(p=>p.Litres).ToArray()},freq="MS",h=horizon,model="timegpt-1"});
            using var response=await http.SendAsync(request,ct);response.EnsureSuccessStatusCode();using var data=await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct),cancellationToken:ct);
            var values=data.RootElement.GetProperty("mean").EnumerateArray().Select(v=>Math.Max(0,v.GetDecimal())).ToArray();if(values.Length!=horizon)throw new JsonException("Unexpected forecast length.");
            return new(history,values.Select((v,i)=>new ForecastPoint(history[^1].Month.AddMonths(i+1),decimal.Round(v,0))).ToArray(),"Nixtla TimeGPT","External forecast based on completed monthly deliveries. Estimates are not guaranteed demand.",true);
        }catch(Exception ex)when(ex is HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException or KeyNotFoundException or OverflowException){if(ct.IsCancellationRequested)throw;log.LogWarning("External demand forecasting unavailable ({Type}); using local planning estimate",ex.GetType().Name);note="The external forecasting service is unavailable.";}
        var average=history.TakeLast(3).Average(p=>p.Litres);var prior=history.Skip(Math.Max(0,history.Count-6)).Take(3).Average(p=>p.Litres);var trend=Math.Clamp((average-prior)/3,-average*.25m,average*.25m);
        var points=Enumerable.Range(1,horizon).Select(i=>new ForecastPoint(history[^1].Month.AddMonths(i),decimal.Round(Math.Max(0,average+trend*i),0))).ToArray();
        return new(history,points,"Local planning estimate",note+" Showing a three-month moving average with a limited trend. This fallback is statistical, not external AI.",false);
    }
}
