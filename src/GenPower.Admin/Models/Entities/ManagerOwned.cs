namespace GenPower.Admin.Models.Entities;

public interface IManagerOwned
{
    string? ManagerId
    {
        get; set;
    }
}
public partial class Area : IManagerOwned
{
}
public partial class Generator : IManagerOwned
{
}
public partial class Plan : IManagerOwned
{
}
public partial class Subscription : IManagerOwned
{
}
public partial class PlanChangeRequest : IManagerOwned
{
}
public partial class MeterReading : IManagerOwned
{
}
public partial class Invoice : IManagerOwned
{
}
public partial class PlanMonthlyPrice : IManagerOwned
{
}
