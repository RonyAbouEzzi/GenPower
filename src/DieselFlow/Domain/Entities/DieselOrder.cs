namespace DieselManagement.Domain.Entities;
public sealed class DieselOrder : Entity
{
public string Number {get;set;}=""; public string CustomerId {get;set;}=""; public string Source {get;set;}="Direct";
public string? ExternalOrderId {get;set;} public string? ExternalOwnerId {get;set;} public string CustomerName {get;set;}=""; public string ContactNumber {get;set;}="";
public string DeliveryAddress {get;set;}=""; public double? Latitude {get;set;} public double? Longitude {get;set;} public DateTime RequestedDate {get;set;}
public string? GeneratorName { get; set; }
public string? DispatchLocation { get; set; }
public decimal? DistanceKm { get; set; }
public decimal RequestedLitres {get;set;} public decimal ApprovedLitres {get;set;} public decimal DeliveredLitres {get;set;}
public decimal PricePerLitre {get;set;} public decimal DeliveryFee {get;set;} public decimal UsdToLbp {get;set;} public decimal Total {get;set;}
public string Status {get;set;}=OrderStates.Pending; public string? TankId {get;set;} public string? WarehouseId {get;set;}
public string? DecisionReason {get;set;} public DateTime? DecidedAt {get;set;} public decimal AcknowledgedLitres {get;set;}
public DateTime? AcknowledgedAt {get;set;} public bool CancellationRequested {get;set;} public bool DeliveryFeeInvoiced {get;set;}
public decimal RemainingLitres=>Math.Max(0,ApprovedLitres-DeliveredLitres);
}
