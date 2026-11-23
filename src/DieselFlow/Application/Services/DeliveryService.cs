using DieselManagement.Application.Abstractions;
using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
using GenPower.Contracts;
namespace DieselManagement.Application.Services;
public sealed class DeliveryService(IDieselRepository r,IDieselEvents events,OrderService orders,IEmployeeDirectory employees,BillingService billing)
{
    public async Task ScheduleAsync(Actor a,string orderId,string truckId,string driverId,DateTime start,DateTime end,decimal quantity,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager);Quantities.Positive(quantity);if(start<DateTime.UtcNow.AddMinutes(-10)||end<=start||end>start.AddDays(2))throw new RuleException("Choose a start time and an end time within two days of it.");
        await using var tx=await r.BeginAsync(ct);await r.NumberAsync("SCHEDULE","SCH-",ct);var o=await orders.Required(orderId,ct);Access.Version(o,version);
        if(o.Status!=OrderStates.Approved)throw new RuleException("Only approved orders with no active delivery can be scheduled.");
        var reservation=await r.FirstAsync(r.Query<StockReservation>().Where(s=>s.OrderId==orderId),ct);if(reservation is null||reservation.RemainingLitres<quantity||o.RemainingLitres<quantity)throw new RuleException("The quantity exceeds the remaining reserved stock.");
        var truck=await r.LockAsync<DeliveryTruck>(truckId,ct);if(!truck.IsActive||quantity>truck.CapacityLitres||truck.CurrentLoadLitres>0)throw new RuleException("Choose an active truck with enough capacity and no fuel awaiting return.");
        if(!await employees.ActiveDriverAsync(driverId,ct))throw new RuleException("Choose an active driver.");
        if(await r.AnyAsync(r.Query<Delivery>().Where(d=>(d.TruckId==truckId||d.DriverId==driverId)&&d.Status!="Delivered"&&d.Status!="Failed"&&d.Status!="Cancelled"&&d.ScheduledAt<end&&d.ScheduledUntil>start),ct))throw new RuleException("This truck or driver already has an overlapping delivery.");
        var d=new Delivery{OrderId=o.Id,TruckId=truck.Id,DriverId=driverId,WarehouseId=o.WarehouseId!,TankId=o.TankId!,ScheduledAt=start,ScheduledUntil=end,PlannedLitres=quantity};r.Add(d);
        orders.History(o,OrderStates.Scheduled,a.Id,$"Delivery scheduled for {start:dd MMM yyyy HH:mm} UTC");await r.SaveAsync(ct);
        if(OrderService.External(o))events.Publish(new DieselDeliveryScheduled(o.ExternalOrderId!,o.ExternalOwnerId!,d.Id,start,d.Status,quantity,DateTime.UtcNow,o.Version));
        events.Notify("Delivery assigned",o.Number,o.Id,userId:driverId);events.Notify("Order awaiting preparation",o.Number,o.Id,role:Roles.Warehouse,warehouseId:d.WarehouseId);Notify(o,"Delivery scheduled",a.Id);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task PrepareAsync(Actor a,string id,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager,Roles.Warehouse);await using var tx=await r.BeginAsync(ct);var (o,d)=await Lock(id,ct);Access.Warehouse(a,d.WarehouseId);Access.Version(d,version);
        if(d.Status!="Assigned"||d.IsPrepared)throw new RuleException("This delivery is already loaded or no longer assigned.");
        var tank=await r.LockAsync<DieselTank>(d.TankId,ct);var truck=await r.LockAsync<DeliveryTruck>(d.TruckId,ct);var res=await r.FirstAsync(r.Query<StockReservation>(true).Where(s=>s.OrderId==o.Id),ct);
        if(res is null||res.RemainingLitres<d.PlannedLitres||tank.ReservedLitres<d.PlannedLitres||tank.CurrentLitres<d.PlannedLitres)throw new RuleException("The reserved fuel is no longer available. Ask a Manager to review it.");
        if(!truck.IsActive||truck.CurrentLoadLitres>0||d.PlannedLitres>truck.CapacityLitres)throw new RuleException("The truck has an outstanding load or insufficient capacity.");
        d.LoadedLitres=d.PlannedLitres;d.UnitCostSnapshot=tank.AverageCostPerLitre;d.IsPrepared=true;tank.CurrentLitres-=d.LoadedLitres;tank.ReservedLitres-=d.LoadedLitres;res.RemainingLitres-=d.LoadedLitres;truck.CurrentLoadLitres+=d.LoadedLitres;
        r.Add(new InventoryMovement{TankId=tank.Id,WarehouseId=tank.WarehouseId,OrderId=o.Id,DeliveryId=d.Id,Type="Truck load",QuantityLitres=-d.LoadedLitres,BalanceAfter=tank.CurrentLitres,UnitCost=d.UnitCostSnapshot,Reason="Delivery prepared",EmployeeId=a.Id});
        events.Notify("Delivery ready",o.Number,o.Id,userId:d.DriverId);events.Audit(a.Id,"Truck loaded",d.Id,$"{d.LoadedLitres} litres");await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task ProgressAsync(Actor a,string id,string status,decimal delivered,string? notes,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Driver);await using var tx=await r.BeginAsync(ct);var (o,d)=await Lock(id,ct);Access.Delivery(a,d);Access.Version(d,version);notes=notes?.Trim()??"";if(notes.Length>500)throw new RuleException("Notes must be no longer than 500 characters.");
        if(status=="In Transit"&&d.Status=="Assigned"){if(!d.IsPrepared)throw new RuleException("The warehouse must load this delivery first.");d.Status=status;orders.History(o,OrderStates.InTransit,a.Id,notes);}
        else if(status=="Arrived"&&d.Status=="In Transit"){d.Status=status;orders.History(o,OrderStates.InTransit,a.Id,"Driver arrived. "+notes);}
        else if(status=="Delivered"&&d.Status=="Arrived"){
            Quantities.Delivery(d.PlannedLitres,d.LoadedLitres,delivered);var truck=await r.LockAsync<DeliveryTruck>(d.TruckId,ct);d.DeliveredLitres=delivered;d.Status=status;d.CompletedAt=DateTime.UtcNow;truck.CurrentLoadLitres-=delivered;o.DeliveredLitres+=delivered;
            orders.History(o,o.RemainingLitres==0?OrderStates.Delivered:OrderStates.Approved,a.Id,$"Delivered {delivered} litres. "+notes);await billing.CreateInvoiceAsync(o,d,ct);
        }
        else if(status=="Failed"&&(d.Status=="Assigned"||d.Status=="In Transit"||d.Status=="Arrived")){
            Access.Text(notes,"Failure reason",500);d.Status=status;d.CompletedAt=DateTime.UtcNow;orders.History(o,OrderStates.Approved,a.Id,"Delivery failed: "+notes);
        }else throw new RuleException("This delivery status transition is not allowed. Refresh the delivery first.");
        d.Notes=notes;await r.SaveAsync(ct);
        if(OrderService.External(o)){
            if(status=="Delivered")events.Publish(new DieselDelivered(o.ExternalOrderId!,o.ExternalOwnerId!,d.Id,delivered,o.DeliveredLitres,o.RemainingLitres,DateTime.UtcNow,o.Version));
            else events.Publish(new DieselDeliveryProgressed(o.ExternalOrderId!,o.ExternalOwnerId!,d.Id,status,notes,DateTime.UtcNow,o.Version));}
        Notify(o,"Delivery "+status.ToLowerInvariant(),a.Id);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task ReturnAsync(Actor a,string id,string reason,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager,Roles.Warehouse);reason=Access.Text(reason,"Return reason",500);await using var tx=await r.BeginAsync(ct);var (o,d)=await Lock(id,ct);Access.Warehouse(a,d.WarehouseId);Access.Version(d,version);
        if(d.Status!="Delivered"&&d.Status!="Failed")throw new RuleException("Finish or fail the delivery before recording a return.");var qty=d.AwaitingReturnLitres;if(qty<=0)throw new RuleException("There is no fuel awaiting return.");
        var tank=await r.LockAsync<DieselTank>(d.TankId,ct);var truck=await r.LockAsync<DeliveryTruck>(d.TruckId,ct);Quantities.Level(tank.CapacityLitres,tank.ReservedLitres,tank.CurrentLitres+qty);
        if(truck.CurrentLoadLitres<qty)throw new RuleException("The truck load is inconsistent. Ask a Manager to review it.");
        tank.AverageCostPerLitre=(tank.CurrentLitres*tank.AverageCostPerLitre+qty*d.UnitCostSnapshot)/(tank.CurrentLitres+qty);tank.CurrentLitres+=qty;truck.CurrentLoadLitres-=qty;d.ReturnedLitres+=qty;
        if(o.Status==OrderStates.Approved){var res=await r.FirstAsync(r.Query<StockReservation>(true).Where(s=>s.OrderId==o.Id),ct)??throw new RuleException("Reservation not found.");res.RemainingLitres+=qty;tank.ReservedLitres+=qty;}
        r.Add(new InventoryMovement{TankId=tank.Id,WarehouseId=tank.WarehouseId,OrderId=o.Id,DeliveryId=d.Id,Type="Truck return",QuantityLitres=qty,BalanceAfter=tank.CurrentLitres,UnitCost=d.UnitCostSnapshot,Reason=reason,EmployeeId=a.Id});events.Audit(a.Id,"Truck return",d.Id,reason);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    private async Task<(DieselOrder,Delivery)> Lock(string id,CancellationToken ct){var snapshot=await r.FirstAsync(r.Query<Delivery>().Where(d=>d.Id==id),ct)??throw new RuleException("Delivery not found.");var o=await orders.Required(snapshot.OrderId,ct);var d=await r.LockAsync<Delivery>(id,ct);return(o,d);}
    private void Notify(DieselOrder o,string title,string actor){events.Notify(title,o.Number,o.Id,customerId:o.CustomerId);events.Notify(title,o.Number,o.Id,role:Roles.Manager);events.Audit(actor,title,o.Id,o.Number);}
}
