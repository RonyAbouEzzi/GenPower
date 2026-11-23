using DieselManagement.Application.Abstractions;
using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
using GenPower.Contracts;
namespace DieselManagement.Application.Services;
public sealed class InventoryService(IDieselRepository r,IDieselEvents events)
{
    public async Task SaveWarehouseAsync(Actor a,string? id,string name,string address,bool active,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager);await using var tx=await r.BeginAsync(ct);
        var w=id is null?new Warehouse():await r.LockAsync<Warehouse>(id,ct)??throw new RuleException("Warehouse not found.");
        if(id is not null)Access.Version(w,version);
        if(!active && await r.AnyAsync(r.Query<DieselTank>().Where(t=>t.WarehouseId==w.Id && (t.IsActive||t.CurrentLitres>0||t.ReservedLitres>0)),ct))throw new RuleException("Deactivate and empty this warehouse's tanks first.");
        w.Name=Access.Text(name,"Name");w.Address=Access.Text(address,"Address",600);w.IsActive=active;if(id is null)r.Add(w);
        events.Audit(a.Id,"Warehouse updated",w.Id,w.Name);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task SaveTankAsync(Actor a,string? id,string warehouse,string name,decimal capacity,decimal minimum,bool active,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager);Quantities.Positive(capacity);if(decimal.Round(minimum,3)!=minimum||minimum<0||minimum>capacity)throw new RuleException("Minimum stock must be between zero and capacity.");
        await using var tx=await r.BeginAsync(ct);var w=await r.LockAsync<Warehouse>(warehouse,ct)??throw new RuleException("Choose a warehouse.");if(!w.IsActive)throw new RuleException("Choose an active warehouse.");
        var t=id is null?new DieselTank{WarehouseId=warehouse}:await r.LockAsync<DieselTank>(id,ct)??throw new RuleException("Tank not found.");
        if(id is not null){Access.Version(t,version);if(t.WarehouseId!=warehouse)throw new RuleException("An existing tank cannot be moved to another warehouse.");}
        if(t.CurrentLitres>capacity)throw new RuleException("Capacity cannot be below the current stock level.");
        if(!active&&(t.CurrentLitres>0||t.ReservedLitres>0))throw new RuleException("A tank must be empty with no reservations before deactivation.");
        if(!active&&await r.AnyAsync(r.Query<Delivery>().Where(d=>d.TankId==t.Id&&d.LoadedLitres>d.DeliveredLitres+d.ReturnedLitres),ct))throw new RuleException("Account for all fuel loaded from this tank before deactivating it.");
        t.Name=Access.Text(name,"Tank name");t.CapacityLitres=capacity;t.MinimumLitres=minimum;t.IsActive=active;if(id is null)r.Add(t);
        events.Audit(a.Id,"Tank updated",t.Id,t.Name);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task MoveAsync(Actor a,string tankId,string type,decimal quantity,decimal? unitCost,string reason,long version,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager,Roles.Warehouse);await using var tx=await r.BeginAsync(ct);
        var t=await r.LockAsync<DieselTank>(tankId,ct)??throw new RuleException("Tank not found.");Access.Warehouse(a,t.WarehouseId);Access.Version(t,version);
        if(!t.IsActive)throw new RuleException("This tank is inactive.");reason=Access.Text(reason,"Reason",500);var before=t.CurrentLitres;
        switch(type){
            case "Incoming":Quantities.Positive(quantity);if(unitCost is null or <0 or >1000 || decimal.Round(unitCost.Value,4)!=unitCost.Value)throw new RuleException("Enter the purchase cost per litre.");
                Quantities.Level(t.CapacityLitres,t.ReservedLitres,before+quantity);t.AverageCostPerLitre=(before*t.AverageCostPerLitre+quantity*unitCost.Value)/(before+quantity);t.CurrentLitres+=quantity;break;
            case "Outgoing":Quantities.Reserve(before,t.ReservedLitres,quantity);t.CurrentLitres-=quantity;break;
            case "Measured level":case "Adjustment":Quantities.Level(t.CapacityLitres,t.ReservedLitres,quantity);t.CurrentLitres=quantity;break;
            default:throw new RuleException("Choose a valid stock movement.");}
        r.Add(new InventoryMovement{TankId=t.Id,WarehouseId=t.WarehouseId,Type=type,QuantityLitres=t.CurrentLitres-before,BalanceAfter=t.CurrentLitres,UnitCost=type=="Incoming"?unitCost:t.AverageCostPerLitre,Reason=reason,EmployeeId=a.Id});
        if(t.AvailableLitres<=t.MinimumLitres){events.Notify("Low diesel stock",$"{t.Name}: {t.AvailableLitres:N0} litres available.",role:Roles.Manager);events.Notify("Low diesel stock",t.Name,role:Roles.Warehouse,warehouseId:t.WarehouseId);}
        events.Audit(a.Id,type,t.Id,reason);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task SetPriceAsync(Actor a, decimal price, decimal fee, decimal rate, decimal perKilometre,
        string dispatchLocation, double latitude, double longitude, CancellationToken ct = default)
    {
        a.Require(Roles.Admin,Roles.Manager);Quantities.Total(1,price,fee);if(decimal.Round(price,4)!=price||decimal.Round(fee,2)!=fee||decimal.Round(rate,2)!=rate)throw new RuleException("Use at most four decimals for the litre price and two for fees and exchange rates.");if(rate<=0||rate>10_000_000)throw new RuleException("Enter a valid USD to LBP exchange rate.");
        dispatchLocation = Access.Text(dispatchLocation, "Dispatch location", 120);
        if (!Geography.ValidPoint(latitude, longitude) || perKilometre is < 0 or > 100 || decimal.Round(perKilometre, 2) != perKilometre)
            throw new RuleException("Enter a dispatch location and a per-kilometre rate with up to two decimals.");
        await using var tx=await r.BeginAsync(ct);await r.NumberAsync("PRICE","PRICE-",ct);
        foreach(var old in await r.ListAsync(r.Query<DieselPrice>(true).Where(p=>p.IsCurrent),ct))old.IsCurrent=false;
        var p = new DieselPrice
        {
            PricePerLitre = price, DeliveryFee = fee, UsdToLbp = rate, PerKilometre = perKilometre, ChangedBy = a.Id,
            DispatchLocation = dispatchLocation, DispatchLatitude = Geography.Normalize(latitude), DispatchLongitude = Geography.Normalize(longitude)
        };
        r.Add(p);
        events.Publish(new DieselPriceCatalogueUpdated("DieselFlow", p.Id, price, fee, rate, p.CreatedAt, p.CreatedAt.Ticks,
            DispatchLocation: p.DispatchLocation, DispatchLatitude: p.DispatchLatitude, DispatchLongitude: p.DispatchLongitude, PerKilometre: perKilometre));
        events.Audit(a.Id, "Price changed", p.Id, $"USD {price}/litre; delivery USD {fee} + USD {perKilometre}/km for external orders");
        await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task SaveTruckAsync(Actor a,string? id,string plate,decimal capacity,string? driver,bool active,long version,IEmployeeDirectory employees,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager);Quantities.Positive(capacity);plate=Access.Text(plate,"Plate number",30).ToUpperInvariant();
        if(driver is not null&&!await employees.ActiveDriverAsync(driver,ct))throw new RuleException("Choose an active driver.");
        await using var tx=await r.BeginAsync(ct);await r.NumberAsync("TRUCK","TRUCK-",ct);
        var t=id is null?new DeliveryTruck():await r.LockAsync<DeliveryTruck>(id,ct)??throw new RuleException("Truck not found.");if(id is not null)Access.Version(t,version);
        if(await r.AnyAsync(r.Query<DeliveryTruck>().Where(v=>v.Id!=t.Id&&v.PlateNumber==plate),ct))throw new RuleException("This plate number is already registered.");
        if(t.CurrentLoadLitres>0||await r.AnyAsync(r.Query<Delivery>().Where(d=>d.TruckId==t.Id&&d.Status!="Delivered"&&d.Status!="Failed"&&d.Status!="Cancelled"),ct))throw new RuleException("Finish this truck's deliveries and return remaining fuel before editing it.");
        t.PlateNumber=plate;t.CapacityLitres=capacity;t.DefaultDriverId=driver;t.IsActive=active;if(id is null)r.Add(t);events.Audit(a.Id,"Truck updated",t.Id,plate);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
}
