namespace GenPower.Contracts;

public interface IDieselEvent { string MessageId { get; } }
public abstract record DieselEvent : IDieselEvent
{ public string MessageId {get;init;}=Guid.NewGuid().ToString(); }

public sealed record DieselOrderPlaced(string OrderId,string GeneratorOwnerId,string CustomerName,string ContactNumber,
    decimal QuantityLiters,string DeliveryAddress,DateTime RequestedDate,DateTime Timestamp,string? Email=null,
    double? Latitude=null,double? Longitude=null,string? PriceId=null,string? GeneratorName=null) : DieselEvent;
public sealed record DieselOrderCancellationRequested(string OrderId,string GeneratorOwnerId,string CancellationReason,DateTime Timestamp) : DieselEvent;
public sealed record DieselPaymentRecorded(string OrderId,string GeneratorOwnerId,string InvoiceId,string PaymentId,
    decimal Amount,string PaymentMethod,DateTime Timestamp,string Outcome="Success") : DieselEvent;
public sealed record DieselDeliveryAcknowledged(string OrderId,string GeneratorOwnerId,decimal ReceivedQuantity,DateTime ConfirmationTimestamp) : DieselEvent;
public sealed record DieselOrderApproved(string OrderId,string GeneratorOwnerId,decimal ApprovedQuantity,decimal PricePerLiter,
    decimal DeliveryFee,decimal TotalAmount,DateTime Timestamp,long Version=1,decimal UsdToLbp=0) : DieselEvent;
public sealed record DieselOrderRejected(string OrderId,string GeneratorOwnerId,string RejectionReason,DateTime Timestamp,long Version=1) : DieselEvent;
public sealed record DieselDeliveryScheduled(string OrderId,string GeneratorOwnerId,string DeliveryId,DateTime ScheduledDate,
    string DeliveryStatus,decimal PlannedQuantity,DateTime Timestamp,long Version=1) : DieselEvent;
public sealed record DieselDelivered(string OrderId,string GeneratorOwnerId,string DeliveryId,decimal DeliveredQuantity,
    decimal CumulativeDeliveredQuantity,decimal RemainingQuantity,DateTime DeliveryTimestamp,long Version=1) : DieselEvent;
public sealed record DieselOrderCancelled(string OrderId,string GeneratorOwnerId,string CancellationStatus,string Reason,
    string OrderStatus,DateTime Timestamp,long Version=1) : DieselEvent;
public sealed record DieselDeliveryProgressed(string OrderId,string GeneratorOwnerId,string DeliveryId,string DeliveryStatus,
    string Notes,DateTime Timestamp,long Version=1) : DieselEvent;
public sealed record DieselPriceCatalogueUpdated(string SupplierName,string PriceId,decimal PricePerLiter,decimal DeliveryFee,
    decimal UsdToLbp,DateTime EffectiveAt,long Version,bool OrderingAvailable=true,
    string? DispatchLocation=null,double? DispatchLatitude=null,double? DispatchLongitude=null,decimal PerKilometre=0) : DieselEvent;
public sealed record DieselInvoiceUpdated(string OrderId,string GeneratorOwnerId,string InvoiceId,string InvoiceNumber,
    string DeliveryId,decimal QuantityLiters,decimal PricePerLiter,decimal DeliveryFee,decimal Total,decimal PaidAmount,
    decimal CreditedAmount,string Status,DateTime IssuedAt,DateTime DueAt,long Version=1,decimal UsdToLbp=0) : DieselEvent;
public sealed record DieselPaymentConfirmed(string OrderId,string GeneratorOwnerId,string PaymentId,string InvoiceId,
    decimal Amount,string Outcome,string Reason,DateTime Timestamp) : DieselEvent;
