using System.ComponentModel.DataAnnotations;
using DieselManagement.Application.Abstractions;
namespace DieselManagement.Web.Models;
public class LoginForm{[Required,EmailAddress]public string Email{get;set;}="";[Required,DataType(DataType.Password)]public string Password{get;set;}="";public string? ReturnUrl{get;set;} public decimal? Litres{get;set;}}
public sealed class RegisterForm:LoginForm{[Required,StringLength(100)]public string Name{get;set;}="";[Required,Phone,StringLength(30)]public string Phone{get;set;}="";[Required,StringLength(600)]public string Address{get;set;}="";[Required,Compare(nameof(Password)),DataType(DataType.Password)]public string ConfirmPassword{get;set;}="";}
public sealed class ProfileForm{[Required,StringLength(100)]public string Name{get;set;}="";[Required,Phone,StringLength(30)]public string Phone{get;set;}="";[DataType(DataType.Password)]public string? CurrentPassword{get;set;}[DataType(DataType.Password)]public string? NewPassword{get;set;}[Compare(nameof(NewPassword)),DataType(DataType.Password)]public string? ConfirmPassword{get;set;}}
public sealed class AddressForm{public string? Id{get;set;}public string? CustomerId{get;set;}[Required,StringLength(100)]public string Label{get;set;}="";[Required,StringLength(600)]public string Address{get;set;}="";public double? Latitude{get;set;}public double? Longitude{get;set;}public bool IsActive{get;set;}=true;public long Version{get;set;}}
public sealed class EmployeeForm{public string? Id{get;set;}[Required,StringLength(100)]public string Name{get;set;}="";[Required,EmailAddress]public string Email{get;set;}="";[Required]public string Role{get;set;}=Roles.Driver;public string? WarehouseId{get;set;}public bool IsActive{get;set;}=true;[DataType(DataType.Password)]public string? Password{get;set;}}
public sealed class WarehouseForm{public string? Id{get;set;}[Required,StringLength(100)]public string Name{get;set;}="";[Required,StringLength(600)]public string Address{get;set;}="";public bool IsActive{get;set;}=true;public long Version{get;set;}}
public sealed class TankForm{public string? Id{get;set;}[Required]public string WarehouseId{get;set;}="";[Required,StringLength(100)]public string Name{get;set;}="";[Range(typeof(decimal),"0.001","2000000")]public decimal CapacityLitres{get;set;}[Range(typeof(decimal),"0","2000000")]public decimal MinimumLitres{get;set;}public bool IsActive{get;set;}=true;public long Version{get;set;}}
public sealed class MoveForm{[Required]public string TankId{get;set;}="";[Required]public string Type{get;set;}="Incoming";public decimal Quantity{get;set;}public decimal? UnitCost{get;set;}[Required,StringLength(500)]public string Reason{get;set;}="";public long Version{get;set;}}
public sealed class PriceForm
{
    [Range(typeof(decimal), "0.0001", "1000")] public decimal Price { get; set; }
    [Range(typeof(decimal), "0", "100000")] public decimal Fee { get; set; }
    [Range(typeof(decimal), "0.01", "10000000")] public decimal UsdToLbp { get; set; } = 89500;
    [Range(typeof(decimal), "0", "100")] public decimal PerKilometre { get; set; }
    [Required, StringLength(120)] public string DispatchLocation { get; set; } = "";
    [Required, StringLength(500)] public string DispatchMapUrl { get; set; } = "";
}
public sealed class OrderForm{[Required]public string CustomerId{get;set;}="";[Required]public string AddressId{get;set;}="";[Range(typeof(decimal),"0.001","2000000")]public decimal Quantity{get;set;}=1000;[DataType(DataType.Date)]public DateTime RequestedDate{get;set;}=DateTime.UtcNow.Date;}
public sealed class TruckForm{public string? Id{get;set;}[Required,StringLength(30)]public string PlateNumber{get;set;}="";[Range(typeof(decimal),"0.001","2000000")]public decimal CapacityLitres{get;set;}public string? DriverId{get;set;}public bool IsActive{get;set;}=true;public long Version{get;set;}}
public sealed class ScheduleForm{[Required]public string OrderId{get;set;}="";[Required]public string TruckId{get;set;}="";[Required]public string DriverId{get;set;}="";public decimal Quantity{get;set;}[DataType(DataType.DateTime)]public DateTime Start{get;set;}=DateTime.UtcNow.AddDays(1);[DataType(DataType.DateTime)]public DateTime End{get;set;}=DateTime.UtcNow.AddDays(1).AddHours(2);public long Version{get;set;}}
public sealed record Paged<T>(IReadOnlyList<T> Rows,int Total,int Page,int Size=15){public int Pages=>Math.Max(1,(int)Math.Ceiling(Total/(double)Size));}
public sealed record OrderDetails(DieselOrder Order,IReadOnlyList<OrderStatusHistory> History,IReadOnlyList<Delivery> Deliveries,IReadOnlyList<Invoice> Invoices,IReadOnlyList<DieselTank> Tanks);
public sealed record DeliveryDetails(Delivery Delivery,DieselOrder Order,DeliveryTruck Truck,string Driver);
public sealed record DeliveryStop(string OrderNumber, string CustomerName, string Address);
public sealed record InvoiceDetails(
    Invoice Invoice,
    DieselOrder Order,
    IReadOnlyList<Payment> Payments,
    IReadOnlyList<Invoice> OrderInvoices);
public sealed record InventoryPage(IReadOnlyList<DieselTank> Tanks,IReadOnlyList<Warehouse> Warehouses,Paged<InventoryMovement> Movements);
public sealed record CustomerDetails(Customer Customer,IReadOnlyList<CustomerAddress> Addresses,IReadOnlyList<DieselOrder> Orders,IReadOnlyList<Invoice> Invoices,IReadOnlyList<Payment> Payments);
public sealed record Metric(string Label, string Value, string Icon, string Unit = "", string Detail = "",
    IReadOnlyList<decimal>? Trend = null);
public sealed record DepotStock(string Name, decimal PhysicalLitres, decimal CapacityLitres);
public sealed record DispatchSummary(int Scheduled, int OnTheRoad, int Delivered);
public sealed record OperationsOverview(int Days, DispatchSummary Dispatch, IReadOnlyList<DepotStock> Depots);
public sealed record Dashboard(
    string? FirstName,
    DateTime Today,
    int PendingCount,
    IReadOnlyList<Metric> Metrics,
    IReadOnlyList<DieselOrder> Orders,
    IReadOnlyList<Delivery> Deliveries,
    IReadOnlyList<DieselTank> LowStock,
    IReadOnlyList<Notification> Notifications,
    IReadOnlyList<string> Labels,
    IReadOnlyList<decimal> HistoryValues,
    OperationsOverview? Operations);
public sealed record ReportRow(string Date,string Reference,string Customer,string Status,decimal Litres,decimal Sales,decimal Payments,decimal Balance,decimal EstimatedCost);
public sealed record PublicDieselPrice(decimal Rate, decimal Fee, decimal UsdToLbp);
public sealed record ReportPage(DateTime From,DateTime To,string Kind,string? CustomerId,string? Status,IReadOnlyList<ReportRow> Rows,DemandPlan? DemandPlan = null);

public sealed record DemandPlan(DemandForecast Forecast, DateTime FirstPlanningMonth, decimal AvailableLitres, bool IsDemo)
{
    public const string StockBasis = "Available stock excludes reservations. Each month uses the same stock snapshot, before future deliveries or stock movements.";

    public IEnumerable<ForecastPoint> PlanningMonths => Forecast.Forecast.Where(point => point.Month >= FirstPlanningMonth);

    public decimal ShortfallFor(ForecastPoint month) => Math.Max(0, month.Litres - AvailableLitres);
}
