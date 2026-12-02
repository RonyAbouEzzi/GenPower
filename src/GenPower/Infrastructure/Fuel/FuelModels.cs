using System.ComponentModel.DataAnnotations;
namespace GenPower.Admin.Fuel;
public sealed class FuelPrice{public int Id{get;set;}=1;public string Supplier{get;set;}="DieselFlow";public string? PriceId{get;set;} public string? DispatchLocation{get;set;} public double? DispatchLatitude{get;set;} public double? DispatchLongitude{get;set;} public decimal PerKilometre{get;set;}public decimal Price{get;set;}public decimal Fee{get;set;}public decimal UsdToLbp{get;set;}public DateTime EffectiveAt{get;set;}public long Version{get;set;}public bool Available{get;set;}}
public sealed class FuelOrder{public string Id{get;set;}=Guid.NewGuid().ToString();public string OwnerId{get;set;}="";public string? GeneratorId{get;set;} public string? GeneratorName{get;set;} public string? WarehouseId{get;set;} public string? WarehouseName{get;set;} public string? DispatchLocation{get;set;} public decimal? DistanceKm{get;set;} public string Name{get;set;}="";public string Phone{get;set;}="";public string Address{get;set;}="";public double? Latitude{get;set;}public double? Longitude{get;set;}public DateTime RequestedDate{get;set;}public DateTime CreatedAt{get;set;}=DateTime.UtcNow;public decimal RequestedLitres{get;set;}public decimal ApprovedLitres{get;set;}public decimal DeliveredLitres{get;set;}public decimal AcknowledgedLitres{get;set;}public decimal Price{get;set;}public decimal Fee{get;set;}public decimal Total{get;set;}public decimal UsdToLbp{get;set;}public string Status{get;set;}="Queued";public string Note{get;set;}="Waiting for supplier confirmation";public DateTime? ScheduledAt{get;set;}public string? CancellationStatus{get;set;}public long SupplierVersion{get;set;}public long Version{get;set;}=1;}
public sealed class FuelInvoice{public string Id{get;set;}="";public string OrderId{get;set;}="";public string OwnerId{get;set;}="";public string Number{get;set;}="";public string DeliveryId{get;set;}="";public decimal Quantity{get;set;}public decimal Price{get;set;}public decimal Fee{get;set;}public decimal Total{get;set;}public decimal Paid{get;set;}public decimal Credited{get;set;}public decimal UsdToLbp{get;set;}public string Status{get;set;}="Unpaid";public DateTime IssuedAt{get;set;}public DateTime DueAt{get;set;}public long SupplierVersion{get;set;}public decimal Balance=>Math.Max(0,Total-Paid-Credited);}
public sealed class FuelPayment
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string InvoiceId { get; set; } = "";
    public string OwnerId { get; set; } = "";
    public decimal Amount { get; set; }
    public string Outcome { get; set; } = "Queued";
    public string RequestedOutcome { get; set; } = "Success";
    public string Note { get; set; } = "Awaiting supplier confirmation";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Method { get; set; } = "Simulation";
    public string? ProviderSessionId { get; set; }
    public DateTime? CheckoutStartedAt { get; set; }
}
public sealed class FuelHistory{public string Id{get;set;}=Guid.NewGuid().ToString();public string OrderId{get;set;}="";public string Status{get;set;}="";public string Detail{get;set;}="";public DateTime CreatedAt{get;set;}=DateTime.UtcNow;}
public sealed class FuelOutbox{public string Id{get;set;}="";public string MessageType{get;set;}="";public string RoutingKey{get;set;}="";public string Payload{get;set;}="";public DateTime CreatedAt{get;set;}=DateTime.UtcNow;public DateTime? PublishedAt{get;set;}public int Attempts{get;set;}public string? LastError{get;set;}}
public sealed class FuelInbox{public string Id{get;set;}="";public string MessageType{get;set;}="";public DateTime CreatedAt{get;set;}=DateTime.UtcNow;}
public sealed class FuelLog{public long Id{get;set;}public string? MessageId{get;set;}public string MessageType{get;set;}="";public string Direction{get;set;}="";public string Status{get;set;}="";public string? Detail{get;set;}public DateTime CreatedAt{get;set;}=DateTime.UtcNow;}
public sealed class FuelOrderForm
{
    public string? QuotedPriceId { get; set; }
    [Required, StringLength(36)] public string WarehouseId { get; set; } = "";
    public long WarehouseVersion { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, Phone, StringLength(30)] public string Phone { get; set; } = "";
    [Range(typeof(decimal), "0.001", "2000000")] public decimal Quantity { get; set; }
    [DataType(DataType.Date)] public DateTime RequestedDate { get; set; } = DateTime.UtcNow.Date;
}
public sealed record FuelIndex(FuelPrice? Price, GenPower.Client.Infrastructure.PageResult<FuelOrder> Listing);
public sealed record FuelDetails(FuelOrder Order,IReadOnlyList<FuelHistory> History,IReadOnlyList<FuelInvoice> Invoices,IReadOnlyList<FuelPayment> Payments);
