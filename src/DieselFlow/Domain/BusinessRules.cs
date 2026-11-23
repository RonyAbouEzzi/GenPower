namespace DieselManagement.Domain;

public sealed class RuleException(string message) : Exception(message);
public static class Roles
{
    public const string Admin="Admin", Manager="Manager", Warehouse="Warehouse", Driver="Driver", Customer="Customer";
    public const string Operators=Admin+","+Manager;
    public static readonly string[] All=[Admin,Manager,Warehouse,Driver,Customer];
}
public static class OrderStates
{
    public const string Pending="Pending", Approved="Approved", Rejected="Rejected", Scheduled="Scheduled", InTransit="In Transit", Delivered="Delivered", Cancelled="Cancelled";
}
public static class Quantities
{
    public static bool IsValid(decimal quantity) =>
        quantity is > 0 and <= 2_000_000 && decimal.Round(quantity, 3) == quantity;

    public static void Positive(decimal quantity)
    { if(!IsValid(quantity)) throw new RuleException("Enter a quantity greater than zero, up to 2,000,000 litres, with at most three decimal places."); }
    public static void Reserve(decimal current,decimal reserved,decimal requested)
    { Positive(requested); if(requested>current-reserved) throw new RuleException("Insufficient available diesel. The requested quantity cannot be reserved."); }
    public static void Level(decimal capacity,decimal reserved,decimal measured)
    { if(decimal.Round(measured,3)!=measured)throw new RuleException("Tank levels accept at most three decimal places."); if(measured<0 || measured>capacity)throw new RuleException("The quantity must be between zero and the tank capacity."); if(measured<reserved)throw new RuleException("This quantity is below the reserved stock. Ask a Manager to review the reservations first."); }
    public static decimal Total(decimal quantity,decimal price,decimal fee)
    { Positive(quantity); if(price<=0 || price>1_000 || fee<0 || fee>100_000)throw new RuleException("Enter a valid price per litre and a non-negative delivery fee."); return decimal.Round(quantity*price+fee,2,MidpointRounding.AwayFromZero); }
    public static bool Acknowledge(decimal delivered,decimal acknowledged,decimal received)
    {
        if(received<=0||received>delivered||decimal.Round(received,3)!=received)throw new RuleException("Confirm a positive quantity no greater than the recorded delivered total.");
        return received>acknowledged;
    }
    public static void Delivery(decimal planned,decimal loaded,decimal delivered)
    { Positive(delivered); if(delivered>planned || delivered>loaded)throw new RuleException("Delivered quantity cannot exceed the planned and loaded quantities."); }
}
public sealed record Actor(string Id,string Role,string? WarehouseId=null,string? CustomerId=null)
{
    public bool IsOperator=>Role is Roles.Admin or Roles.Manager;
    public void Require(params string[] roles)
    { if(!roles.Contains(Role))throw new RuleException("You do not have permission to perform this action."); }
}
