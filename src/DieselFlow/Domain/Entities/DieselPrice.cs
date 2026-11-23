namespace DieselManagement.Domain.Entities;
public sealed class DieselPrice : Entity
{
public decimal PricePerLitre {get;set;} public decimal DeliveryFee {get;set;} public decimal UsdToLbp {get;set;}
public decimal PerKilometre { get; set; }
public string? DispatchLocation { get; set; }
public double? DispatchLatitude { get; set; }
public double? DispatchLongitude { get; set; }
public string ChangedBy {get;set;}=""; public bool IsCurrent {get;set;}=true;
}
