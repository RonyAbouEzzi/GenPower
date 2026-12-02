using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Fuel;
public sealed class FuelMessageHandler(FuelDbContext db, FuelStorageService storage):IMessageHandler
{
    public async Task HandleAsync(MessageEnvelope e,CancellationToken ct)
    {
        if(e.MessageType==nameof(DieselPriceCatalogueUpdated)){var m=e.Read<DieselPriceCatalogueUpdated>();if(m.PricePerLiter<=0||m.DeliveryFee<0||m.PerKilometre is < 0 or > 100||(m.DispatchLocation is not null && (m.DispatchLocation.Length > 120 || !Geography.ValidPoint(m.DispatchLatitude,m.DispatchLongitude))))throw new PermanentMessageException("Invalid supplier price.");var p=await db.Prices.SingleOrDefaultAsync(ct);if(p is null){p=new FuelPrice();db.Prices.Add(p);}if(m.Version>p.Version){p.Supplier=m.SupplierName;p.Price=m.PricePerLiter;p.Fee=m.DeliveryFee;p.UsdToLbp=m.UsdToLbp;p.PriceId=m.PriceId;p.DispatchLocation=m.DispatchLocation;p.DispatchLatitude=m.DispatchLatitude;p.DispatchLongitude=m.DispatchLongitude;p.PerKilometre=m.PerKilometre;p.Version=m.Version;p.EffectiveAt=m.EffectiveAt;p.Available=m.OrderingAvailable;}return;}
        if(!e.Payload.TryGetProperty("orderId",out var orderKey)||!e.Payload.TryGetProperty("generatorOwnerId",out var ownerKey))throw new PermanentMessageException("Supplier event has no order owner.");
        var id=orderKey.GetString();var owner=ownerKey.GetString();var o=await db.Orders.SingleOrDefaultAsync(o=>o.Id==id&&o.OwnerId==owner,ct)??throw new PermanentMessageException("Supplier event does not match an owned order.");
        var version=e.Payload.TryGetProperty("version",out var v)?v.GetInt64():0;var fresh=version>o.SupplierVersion;string? detail=null;string? status=null;
        switch(e.MessageType){
        case nameof(DieselOrderApproved):
            var approved = e.Read<DieselOrderApproved>();
            if (fresh || o.ApprovedLitres == 0)
            {
                if (approved.ApprovedQuantity <= 0 || approved.ApprovedQuantity > o.RequestedLitres ||
                    approved.ApprovedQuantity < o.DeliveredLitres)
                    throw new PermanentMessageException("The approved quantity is outside the order quantity.");
                o.ApprovedLitres = approved.ApprovedQuantity;
                o.Price = approved.PricePerLiter;
                o.Fee = approved.DeliveryFee;
                o.Total = approved.TotalAmount;
                o.UsdToLbp = approved.UsdToLbp;
            }
            if (fresh)
            {
                o.Status = "Approved";
                o.Note = "Supplier approved the order and reserved stock.";
            }
            status = "Approved";
            detail = $"Supplier approved {approved.ApprovedQuantity} litres.";
            break;
        case nameof(DieselOrderRejected):var rejected=e.Read<DieselOrderRejected>();if(fresh){o.Status="Rejected";o.Note=rejected.RejectionReason;}status="Rejected";detail=rejected.RejectionReason;break;
        case nameof(DieselDeliveryScheduled):var scheduled=e.Read<DieselDeliveryScheduled>();if(fresh){o.Status="Scheduled";o.ScheduledAt=scheduled.ScheduledDate;o.Note="Delivery scheduled";}status="Scheduled";detail=$"{scheduled.PlannedQuantity} litres scheduled for {scheduled.ScheduledDate:dd MMM yyyy HH:mm} UTC.";break;
        case nameof(DieselDeliveryProgressed):var progress=e.Read<DieselDeliveryProgressed>();if(fresh){o.Status=progress.DeliveryStatus=="Failed"?"Approved":progress.DeliveryStatus;o.Note=progress.Notes;}status=progress.DeliveryStatus;detail=progress.Notes;break;
        case nameof(DieselDelivered):
            var delivered = e.Read<DieselDelivered>();
            var cumulative = delivered.CumulativeDeliveredQuantity;
            if (cumulative <= 0 || cumulative > o.RequestedLitres || decimal.Round(cumulative, 3) != cumulative ||
                (o.ApprovedLitres > 0 && cumulative > o.ApprovedLitres))
                throw new PermanentMessageException("The delivered total is outside the order quantity.");
            var increment = Math.Max(0, cumulative - o.DeliveredLitres);
            if (increment == 0) return;
            // Apply cumulative receipts even if a newer dispatch status arrived first.
            var unallocated = await storage.StoreDeliveryAsync(o, increment, ct);
            o.DeliveredLitres = cumulative;
            if (fresh)
            {
                o.Status = delivered.RemainingQuantity == 0 ? "Delivered" : "Approved";
                o.Note = delivered.RemainingQuantity == 0 ? "All approved fuel delivered." : "Partial delivery recorded; the remaining quantity awaits scheduling.";
            }
            status = "Delivery recorded";
            detail = o.WarehouseId is null
                ? $"{increment:0.###} L delivered; {cumulative:0.###} L total."
                : $"{increment - unallocated:0.###} L added to warehouse tanks; {cumulative:0.###} L delivered in total.";
            if (unallocated > 0)
                detail += $" {unallocated:0.###} L awaits tank space.";
            break;
        case nameof(DieselOrderCancelled):var cancelled=e.Read<DieselOrderCancelled>();if(version>=o.SupplierVersion){o.CancellationStatus=cancelled.CancellationStatus;o.Note=cancelled.Reason;o.Status=cancelled.OrderStatus;}status="Cancellation "+cancelled.CancellationStatus;detail=cancelled.Reason;break;
        case nameof(DieselInvoiceUpdated):
            var invoice=e.Read<DieselInvoiceUpdated>();var i=await db.Invoices.FindAsync([invoice.InvoiceId],ct);if(i is not null&&(i.OwnerId!=owner||i.OrderId!=id))throw new PermanentMessageException("Invoice ownership mismatch.");
            if(i is null){i=new FuelInvoice{Id=invoice.InvoiceId,OrderId=o.Id,OwnerId=o.OwnerId};db.Invoices.Add(i);}if(invoice.Version>i.SupplierVersion){i.Number=invoice.InvoiceNumber;i.DeliveryId=invoice.DeliveryId;i.Quantity=invoice.QuantityLiters;i.Price=invoice.PricePerLiter;i.Fee=invoice.DeliveryFee;i.Total=invoice.Total;i.Paid=invoice.PaidAmount;i.Credited=invoice.CreditedAmount;i.Status=invoice.Status;i.IssuedAt=invoice.IssuedAt;i.DueAt=invoice.DueAt;i.SupplierVersion=invoice.Version;i.UsdToLbp=invoice.UsdToLbp;}status="Invoice updated";detail=invoice.InvoiceNumber+": "+invoice.Status;break;
        case nameof(DieselPaymentConfirmed):
            var payment = e.Read<DieselPaymentConfirmed>();
            var attempt = await db.Payments.SingleOrDefaultAsync(p => p.Id == payment.PaymentId &&
                p.OwnerId == owner && p.InvoiceId == payment.InvoiceId && p.Amount == payment.Amount, ct);
            if (attempt?.Method == FuelCheckoutService.Method)
            {
                if (attempt.Outcome == "Reserving" && payment.Outcome is "Pending" or "Failed")
                {
                    attempt.Outcome = payment.Outcome == "Pending" ? "Ready" : "Failed";
                    attempt.Note = attempt.Outcome == "Ready" ? "Balance reserved. Continue to Stripe Checkout." : payment.Reason;
                }
                else if (attempt.Outcome == "Queued" && payment.Outcome is "Success" or "Failed")
                {
                    attempt.Outcome = attempt.RequestedOutcome == "Success" && payment.Outcome == "Failed"
                        ? "Review" : payment.Outcome;
                    attempt.Note = attempt.Outcome == "Review"
                        ? "Stripe confirmed the payment. DieselFlow could not post it. Contact the supplier before paying again."
                        : payment.Reason;
                }
            }
            else if (attempt is not null && attempt.Outcome is "Queued" or "Pending")
            {
                attempt.Outcome = payment.Outcome;
                attempt.Note = payment.Reason;
            }
            status = "Payment " + payment.Outcome;
            detail = payment.Reason;
            break;
        default:throw new PermanentMessageException("Unsupported GenPower supplier event.");}
        if(fresh&&e.MessageType is not (nameof(DieselInvoiceUpdated) or nameof(DieselPaymentConfirmed)))o.SupplierVersion=version;
        if(status is not null)db.History.Add(new FuelHistory{OrderId=o.Id,Status=status,Detail=detail??"",CreatedAt=e.OccurredAtUtc});
    }
}
