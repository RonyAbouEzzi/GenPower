using DieselManagement.Application.Abstractions;
using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
using GenPower.Contracts;
namespace DieselManagement.Application.Services;
public sealed class OrderService(IDieselRepository r,IDieselEvents events)
{
    public async Task<string> PlaceAsync(Actor a,string customerId,string addressId,decimal quantity,DateTime requested,CancellationToken ct=default)
    {
        Access.Customer(a,customerId);var c=await r.FindAsync<Customer>(customerId,ct)??throw new RuleException("Customer not found.");if(!c.IsActive)throw new RuleException("This customer is inactive.");
        var address=await r.FindAsync<CustomerAddress>(addressId,ct);if(address is null||address.CustomerId!=c.Id||!address.IsActive)throw new RuleException("Choose an active delivery address belonging to this customer.");
        return await CreateAsync(c,quantity,address.Address,address.Latitude,address.Longitude,requested,a.Id,null,ct);
    }
    public async Task ReceiveAsync(DieselOrderPlaced m,CancellationToken ct)
    {
        if(await r.AnyAsync(r.Query<DieselOrder>().Where(o=>o.Source=="GenPower"&&o.ExternalOrderId==m.OrderId),ct))return;
        await r.NumberAsync("EXTERNAL-CUSTOMER","EXTERNAL-CUSTOMER-",ct);
        var c=await r.FirstAsync(r.Query<Customer>(true).Where(c=>c.Source=="GenPower"&&c.ExternalOwnerId==m.GeneratorOwnerId),ct);
        if(c is null){c=new Customer{Source="GenPower",ExternalOwnerId=Access.Text(m.GeneratorOwnerId,"Owner ID",36),Name=Access.Text(m.CustomerName,"Name"),Phone=Access.Text(m.ContactNumber,"Contact number",30),Email=m.Email??""};r.Add(c);await r.SaveAsync(ct);}
        if(!c.IsActive){events.Publish(new DieselOrderRejected(m.OrderId,m.GeneratorOwnerId,"This supplier customer account is inactive.",DateTime.UtcNow));return;}
        // Contact details are supplied for this specific order; issued orders keep their own snapshots.
        c.Name=Access.Text(m.CustomerName,"Customer name");c.Phone=Access.Text(m.ContactNumber,"Contact number",30);
        if(m.Email is not null){if(m.Email.Length>255)throw new RuleException("The customer email is too long.");c.Email=m.Email;}
        await CreateAsync(c,m.QuantityLiters,m.DeliveryAddress,m.Latitude,m.Longitude,m.RequestedDate,"GenPower",m.OrderId,ct,true,m.PriceId,m.GeneratorName);
    }
    private async Task<string> CreateAsync(Customer c,decimal qty,string address,double? lat,double? lng,DateTime date,string actor,string? external,CancellationToken ct,bool queued=false,string? priceId=null,string? generatorName=null)
    {
        Quantities.Positive(qty);address=Access.Text(address,"Delivery address",600);Access.Coordinates(lat,lng);
        if(!queued&&date.Date<DateTime.UtcNow.Date)throw new RuleException("Choose today or a later delivery date.");if(date>DateTime.UtcNow.AddYears(1))throw new RuleException("Choose a delivery date within the next year.");
        await using var tx = await r.BeginAsync(ct);
        var prices = r.Query<DieselPrice>();
        var p = priceId is null
            ? await r.FirstAsync(prices.Where(x => x.IsCurrent).OrderByDescending(x => x.CreatedAt), ct)
                ?? throw new RuleException("The supplier has not published a diesel price yet. Please try again after pricing is available.")
            : await r.FirstAsync(prices.Where(x => x.Id == priceId), ct)
                ?? throw new RuleException("The quoted price is unavailable. Request a new estimate.");
        decimal? distance = null;
        var fee = p.DeliveryFee;
        if (priceId is not null)
        {
            if (!Geography.ValidPoint(p.DispatchLatitude, p.DispatchLongitude) || !Geography.ValidPoint(lat, lng) ||
                string.IsNullOrWhiteSpace(p.DispatchLocation))
                throw new RuleException("A dispatch location and a delivery pin are required for distance pricing.");
            distance = DieselDeliveryPricing.DistanceKilometres(p.DispatchLatitude!.Value, p.DispatchLongitude!.Value, lat!.Value, lng!.Value);
            fee = DieselDeliveryPricing.Fee(p.DeliveryFee, p.PerKilometre, distance.Value);
        }
        var o = new DieselOrder
        {
            Number = await r.NumberAsync("ORD", "ORD-", ct), CustomerId = c.Id, Source = c.Source,
            ExternalOwnerId = c.ExternalOwnerId, ExternalOrderId = external, CustomerName = c.Name, ContactNumber = c.Phone,
            DeliveryAddress = address, Latitude = lat, Longitude = lng, RequestedDate = date, RequestedLitres = qty,
            GeneratorName = generatorName is null ? null : Access.Text(generatorName, "Generator name", 100),
            DispatchLocation = distance.HasValue ? p.DispatchLocation : null, DistanceKm = distance,
            PricePerLitre = p.PricePerLitre, DeliveryFee = fee, UsdToLbp = p.UsdToLbp, Total = Quantities.Total(qty, p.PricePerLitre, fee)
        };
        r.Add(o);r.Add(new DieselOrderItem{OrderId=o.Id,QuantityLitres=qty,PricePerLitre=p.PricePerLitre,Amount=qty*p.PricePerLitre});History(o,"Pending",actor,"Order placed");
        events.Notify("New diesel order",$"{o.Number}: {qty:N0} litres for {c.Name}",o.Id,role:Roles.Manager);events.Audit(actor,"Order placed",o.Id,o.Number);await r.SaveAsync(ct);await tx.CommitAsync(ct);return o.Id;
    }
    public async Task ApproveAsync(Actor a,string id,string tankId,decimal quantity,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager);await using var tx=await r.BeginAsync(ct);var o=await Required(id,ct);Access.Version(o,version);
        if(o.Status!=OrderStates.Pending)throw new RuleException("Only pending orders can be approved.");Quantities.Positive(quantity);if(quantity>o.RequestedLitres)throw new RuleException("Approval cannot exceed the requested quantity.");
        var tank=await r.LockAsync<DieselTank>(tankId,ct)??throw new RuleException("Choose a tank.");if(!tank.IsActive)throw new RuleException("This tank is inactive.");Quantities.Reserve(tank.CurrentLitres,tank.ReservedLitres,quantity);
        tank.ReservedLitres+=quantity;o.ApprovedLitres=quantity;o.TankId=tank.Id;o.WarehouseId=tank.WarehouseId;o.DecidedAt=DateTime.UtcNow;o.Total=Quantities.Total(quantity,o.PricePerLitre,o.DeliveryFee);
        r.Add(new StockReservation{OrderId=o.Id,TankId=tank.Id,RemainingLitres=quantity});History(o,OrderStates.Approved,a.Id,$"{quantity:N0} litres reserved");
        await r.SaveAsync(ct);if(External(o))events.Publish(new DieselOrderApproved(o.ExternalOrderId!,o.ExternalOwnerId!,quantity,o.PricePerLitre,o.DeliveryFee,o.Total,DateTime.UtcNow,o.Version,o.UsdToLbp));
        if(tank.AvailableLitres<=tank.MinimumLitres){events.Notify("Low diesel stock",$"{tank.Name}: {tank.AvailableLitres:N0} litres available after reservations.",role:Roles.Manager);events.Notify("Low diesel stock",tank.Name,role:Roles.Warehouse,warehouseId:tank.WarehouseId);}
        Changed(o,a.Id,"Order approved");await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task RejectAsync(Actor a,string id,string reason,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager);reason=Access.Text(reason,"Rejection reason",500);await using var tx=await r.BeginAsync(ct);var o=await Required(id,ct);Access.Version(o,version);
        if(o.Status!=OrderStates.Pending)throw new RuleException("Only pending orders can be rejected.");o.DecisionReason=reason;o.DecidedAt=DateTime.UtcNow;History(o,OrderStates.Rejected,a.Id,reason);await r.SaveAsync(ct);
        if(External(o))events.Publish(new DieselOrderRejected(o.ExternalOrderId!,o.ExternalOwnerId!,reason,DateTime.UtcNow,o.Version));Changed(o,a.Id,"Order rejected");await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task CancelAsync(Actor a,string id,string reason,long? version,CancellationToken ct=default)
    {
        reason=Access.Text(reason,"Cancellation reason",500);await using var tx=await r.BeginAsync(ct);var o=await Required(id,ct);if(version.HasValue)Access.Version(o,version.Value);Access.Customer(a,o.CustomerId);
        if(o.Status is OrderStates.Delivered or OrderStates.Rejected or OrderStates.Cancelled)throw new RuleException("This order cannot be cancelled.");
        if(await r.AnyAsync(r.Query<Delivery>().Where(d=>d.OrderId==id&&(d.LoadedLitres>d.DeliveredLitres+d.ReturnedLitres||d.Status=="In Transit"||d.Status=="Arrived")),ct))throw new RuleException("Fuel has already been loaded or dispatched. Contact the supplier and record its return before cancelling the remaining order.");
        if(o.TankId is not null){var tank=await r.LockAsync<DieselTank>(o.TankId,ct)??throw new RuleException("Reserved tank not found.");var reservation=await r.FirstAsync(r.Query<StockReservation>(true).Where(s=>s.OrderId==id),ct);if(reservation is not null){tank.ReservedLitres-=reservation.RemainingLitres;reservation.RemainingLitres=0;}}
        foreach(var d in await r.ListAsync(r.Query<Delivery>(true).Where(d=>d.OrderId==id&&d.Status=="Assigned"),ct))d.Status="Cancelled";
        o.CancellationRequested=false;o.DecisionReason=reason;History(o,OrderStates.Cancelled,a.Id,reason);await r.SaveAsync(ct);
        if(External(o))events.Publish(new DieselOrderCancelled(o.ExternalOrderId!,o.ExternalOwnerId!,"Accepted",reason,o.Status,DateTime.UtcNow,o.Version));Changed(o,a.Id,"Order cancelled");await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task ExternalCancellationAsync(DieselOrderCancellationRequested m,CancellationToken ct)
    {
        var o=await ExternalOrder(m.OrderId,m.GeneratorOwnerId,ct);try{await CancelAsync(new Actor("GenPower",Roles.Customer,CustomerId:o.CustomerId),o.Id,m.CancellationReason,null,ct);}
        catch(RuleException e){events.Publish(new DieselOrderCancelled(m.OrderId,m.GeneratorOwnerId,"Declined",e.Message,o.Status,DateTime.UtcNow,o.Version));}
    }
    public async Task AcknowledgeAsync(Actor a,string id,decimal received,long? version,CancellationToken ct=default)
    {
        await using var tx=await r.BeginAsync(ct);var o=await Required(id,ct);Access.Customer(a,o.CustomerId);if(version.HasValue)Access.Version(o,version.Value);
        if(!Quantities.Acknowledge(o.DeliveredLitres,o.AcknowledgedLitres,received))return;
        o.AcknowledgedLitres=received;o.AcknowledgedAt=DateTime.UtcNow;events.Audit(a.Id,"Receipt acknowledged",o.Id,$"{received} litres");events.Notify("Receipt confirmed",o.Number,o.Id,role:Roles.Manager);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public Task<DieselOrder> Required(string id,CancellationToken ct)=>RequiredCore(id,ct);
    private async Task<DieselOrder> RequiredCore(string id,CancellationToken ct)=>await r.LockAsync<DieselOrder>(id,ct)??throw new RuleException("Order not found.");
    public async Task<DieselOrder> ExternalOrder(string external,string owner,CancellationToken ct)=>await r.FirstAsync(r.Query<DieselOrder>().Where(o=>o.Source=="GenPower"&&o.ExternalOrderId==external&&o.ExternalOwnerId==owner),ct)??throw new RuleException("External order not found for this owner.");
    public void History(DieselOrder o,string status,string actor,string note){o.Status=status;r.Add(new OrderStatusHistory{OrderId=o.Id,Status=status,EmployeeId=actor,Note=note});}
    private void Changed(DieselOrder o,string actor,string title){events.Notify(title,o.Number,o.Id,customerId:o.CustomerId);events.Audit(actor,title,o.Id,o.Number);}
    public static bool External(DieselOrder o)=>o.Source=="GenPower"&&o.ExternalOrderId is not null&&o.ExternalOwnerId is not null;
}
