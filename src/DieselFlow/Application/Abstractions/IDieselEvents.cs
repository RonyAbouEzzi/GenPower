using DieselManagement.Domain.Entities;
namespace DieselManagement.Application.Abstractions;
public interface IDieselEvents
{
    void Publish<T>(T message,string? correlationId=null);
    void Notify(string title,string body,string? orderId=null,string? customerId=null,string? role=null,string? warehouseId=null,string? userId=null);
    void Audit(string actor,string action,string entity,string detail);
}
public interface IEmployeeDirectory
{
    Task<bool> ActiveDriverAsync(string userId,CancellationToken ct=default);
}
public sealed record ForecastPoint(DateTime Month,decimal Litres);
public sealed record DemandForecast(IReadOnlyList<ForecastPoint> History,IReadOnlyList<ForecastPoint> Forecast,string Source,string Note,bool External);
public interface IDemandForecaster
{
    Task<DemandForecast> ForecastAsync(IReadOnlyList<ForecastPoint> history,int horizon,CancellationToken ct);
}
