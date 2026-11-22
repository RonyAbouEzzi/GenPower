using GenPower.Contracts;
using GenPower.Admin.Data;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
namespace GenPower.Admin.Fuel;
public sealed class FuelService(FuelDbContext db,AdminDbContext adminDb,ManagerScope scope,UserManager<GenPower.Admin.Models.ApplicationUser> users)
{
    public IQueryable<FuelOrder> Orders=>db.Orders.AsNoTracking().Where(o=>scope.IsAdmin||o.OwnerId==scope.ManagerId);
    public void Publish<T>(T message){var e=MessageEnvelope.Create(message);db.Outbox.Add(new FuelOutbox{Id=e.MessageId,MessageType=e.MessageType,RoutingKey=MessageRoutes.For(e.MessageType),Payload=e.Serialize()});}
    public IQueryable<GenPower.Admin.Models.Entities.Generator> Generators =>
        adminDb.Generators.AsNoTracking().Where(g => g.IsActive && g.ManagerId != null);

    public async Task<string> PlaceAsync(FuelOrderForm f, CancellationToken ct)
    {
        var generator = await Generators.SingleOrDefaultAsync(g => g.Id == f.GeneratorId, ct);
        if (generator?.ManagerId is not string owner)
            throw new BusinessRuleException("Choose an active generator that belongs to your workspace.");
        var user = await users.FindByIdAsync(owner);
        if (user is null || !await users.IsInRoleAsync(user, "Manager"))
            throw new BusinessRuleException("This generator needs a valid manager before you can order.");
        if (f.Quantity <= 0 || f.Quantity > 2_000_000 || decimal.Round(f.Quantity, 3) != f.Quantity)
            throw new BusinessRuleException("Enter a positive quantity up to 2,000,000 litres, with at most three decimal places.");
        if (f.RequestedDate.Date < DateTime.UtcNow.Date || f.RequestedDate > DateTime.UtcNow.AddYears(1))
            throw new BusinessRuleException("Choose a delivery date from today through the next year.");
        if (string.IsNullOrWhiteSpace(f.Name) || f.Name.Length > 100 ||
            string.IsNullOrWhiteSpace(f.Phone) || f.Phone.Length > 30 || string.IsNullOrWhiteSpace(f.Address) || f.Address.Length > 600)
            throw new BusinessRuleException("Enter the customer name, contact number and full delivery address.");
        if (!Geography.ValidPoint(f.Latitude, f.Longitude))
            throw new BusinessRuleException("Place the delivery pin on the map.");

        var price = await db.Prices.AsNoTracking().SingleOrDefaultAsync(ct);
        if (price is null || !price.Available || string.IsNullOrWhiteSpace(price.PriceId) || string.IsNullOrWhiteSpace(price.DispatchLocation) ||
            !Geography.ValidPoint(price.DispatchLatitude, price.DispatchLongitude))
            throw new BusinessRuleException("Wait for the supplier to publish a price and dispatch location.");
        if (price.PriceId != f.QuotedPriceId)
            throw new BusinessRuleException("The supplier updated its pricing. Review the latest estimate before sending.");

        var lat = Geography.Normalize(f.Latitude!.Value);
        var lng = Geography.Normalize(f.Longitude!.Value);
        var distance = DieselDeliveryPricing.DistanceKilometres(price.DispatchLatitude!.Value, price.DispatchLongitude!.Value, lat, lng);
        var fee = DieselDeliveryPricing.Fee(price.Fee, price.PerKilometre, distance);
        if (fee > 100_000)
            throw new BusinessRuleException("This location is outside the supplier's delivery pricing range.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var order = new FuelOrder
        {
            OwnerId = owner, GeneratorId = generator.Id, GeneratorName = generator.Name,
            Name = f.Name.Trim(), Phone = f.Phone.Trim(), Address = f.Address.Trim(), Latitude = lat, Longitude = lng,
            DispatchLocation = price.DispatchLocation, DistanceKm = distance, RequestedLitres = f.Quantity, RequestedDate = f.RequestedDate,
            Price = price.Price, Fee = fee, UsdToLbp = price.UsdToLbp,
            Total = decimal.Round(f.Quantity * price.Price + fee, 2, MidpointRounding.AwayFromZero)
        };
        db.Orders.Add(order);
        db.History.Add(new FuelHistory { OrderId = order.Id, Status = order.Status, Detail = "Order queued for the diesel supplier." });
        Publish(new DieselOrderPlaced(order.Id, owner, order.Name, order.Phone, order.RequestedLitres, order.Address,
            order.RequestedDate, DateTime.UtcNow, user.Email, order.Latitude, order.Longitude, price.PriceId, order.GeneratorName));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return order.Id;
    }
    public async Task CancelAsync(string id,string reason,long version,CancellationToken ct){await using var tx=await db.Database.BeginTransactionAsync(ct);var o=await Lock(id,version,ct);if(o.Status is "Delivered" or "Rejected" or "Cancelled"||o.CancellationStatus=="Requested")throw new BusinessRuleException("This order cannot be cancelled or a cancellation is already awaiting review.");if(string.IsNullOrWhiteSpace(reason)||reason.Length>500)throw new BusinessRuleException("A cancellation reason of up to 500 characters is required.");o.CancellationStatus="Requested";o.Note="Cancellation awaiting supplier review";Publish(new DieselOrderCancellationRequested(o.Id,o.OwnerId,reason.Trim(),DateTime.UtcNow));db.History.Add(new FuelHistory{OrderId=o.Id,Status="Cancellation requested",Detail=reason.Trim()});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
    public async Task PayAsync(string invoiceId,decimal amount,string outcome,string attempt,CancellationToken ct){if(outcome is not ("Success" or "Failed" or "Pending")||amount<=0||decimal.Round(amount,2)!=amount||!Guid.TryParse(attempt,out _))throw new BusinessRuleException("Enter a valid payment amount and simulated result.");await using var tx=await db.Database.BeginTransactionAsync(ct);var i=(await db.Invoices.FromSqlInterpolated($"SELECT * FROM fuel_invoices WHERE Id={invoiceId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();if(i is null||!await Orders.AnyAsync(o=>o.Id==i.OrderId,ct))throw new BusinessRuleException("Invoice not found for your account.");if(await db.Payments.AnyAsync(p=>p.Id==attempt,ct))throw new BusinessRuleException("This payment attempt has already been sent.");var outstanding=await db.Payments.Where(p=>p.InvoiceId==i.Id&&(p.Outcome=="Queued"||p.Outcome=="Pending")).SumAsync(p=>p.Amount,ct);if(amount>i.Balance-outstanding)throw new BusinessRuleException("The amount exceeds the balance after pending payments. Wait for supplier confirmation or resolve pending payments in DieselFlow.");
        var p=new FuelPayment{Id=attempt,InvoiceId=i.Id,OwnerId=i.OwnerId,Amount=amount,RequestedOutcome=outcome};db.Payments.Add(p);Publish(new DieselPaymentRecorded(i.OrderId,i.OwnerId,i.Id,p.Id,amount,"Simulation",DateTime.UtcNow,outcome));await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
    public async Task AcknowledgeAsync(string id,long version,CancellationToken ct){await using var tx=await db.Database.BeginTransactionAsync(ct);var o=await Lock(id,version,ct);if(o.DeliveredLitres<=o.AcknowledgedLitres)throw new BusinessRuleException("There is no new delivered quantity to confirm.");o.AcknowledgedLitres=o.DeliveredLitres;Publish(new DieselDeliveryAcknowledged(o.Id,o.OwnerId,o.AcknowledgedLitres,DateTime.UtcNow));db.History.Add(new FuelHistory{OrderId=o.Id,Status="Receipt confirmed",Detail=$"Owner confirmed {o.AcknowledgedLitres} litres received."});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
    public async Task ResolveAsync(string id,string outcome,CancellationToken ct){if(outcome is not ("Success" or "Failed"))throw new BusinessRuleException("Choose successful or failed.");await using var tx=await db.Database.BeginTransactionAsync(ct);var p=(await db.Payments.FromSqlInterpolated($"SELECT * FROM fuel_payments WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();if(p is null||p.Outcome!="Pending")throw new BusinessRuleException("This payment is not pending.");var i=await db.Invoices.SingleAsync(i=>i.Id==p.InvoiceId,ct);if(!await Orders.AnyAsync(o=>o.Id==i.OrderId,ct))throw new BusinessRuleException("Payment not found for your account.");p.Outcome="Queued";p.RequestedOutcome=outcome;p.Note="Resolution awaiting supplier confirmation";Publish(new DieselPaymentRecorded(i.OrderId,i.OwnerId,i.Id,p.Id,p.Amount,"Simulation",DateTime.UtcNow,outcome));await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
    private async Task<FuelOrder> Lock(string id,long version,CancellationToken ct){var o=(await db.Orders.FromSqlInterpolated($"SELECT * FROM fuel_orders WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();if(o is null||(!scope.IsAdmin&&o.OwnerId!=scope.ManagerId))throw new BusinessRuleException("Order not found for your account.");if(o.Version!=version)throw new BusinessRuleException("This order changed. Refresh and try again.");return o;}
}
