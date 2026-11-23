namespace GenPower.Admin.Models.Entities;

// Maps the SQL-defined plan_monthly_prices table; prices belong to one plan and month.
public partial class PlanMonthlyPrice
{
    public decimal Maintenance
    {
        get; set;
    }

    public string? ManagerId
    {
        get; set;
    }

    public string PlanId { get; set; } = null!;
    public string Period { get; set; } = null!;
    public string BillingType { get; set; } = null!;
    public decimal? PricePerKwh
    {
        get; set;
    }
    public decimal? FixedMonthlyAmount
    {
        get; set;
    }
    public long Version
    {
        get; set;
    }
    public virtual Plan Plan { get; set; } = null!;
}
