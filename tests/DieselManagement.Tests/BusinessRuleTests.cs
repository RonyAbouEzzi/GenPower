using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
using DieselManagement.Application.Services;
using GenPower.Contracts;
namespace DieselManagement.Tests;
public sealed class BusinessRuleTests
{
    [Theory][InlineData("0")][InlineData("-1")][InlineData("2000001")][InlineData("1.0001")]public void Invalid_quantities_are_rejected(string value)=>Assert.Throws<RuleException>(()=>Quantities.Positive(decimal.Parse(value,System.Globalization.CultureInfo.InvariantCulture)));
    [Fact]public void Reservations_cannot_use_already_reserved_stock(){Quantities.Reserve(1000,300,700);Assert.Throws<RuleException>(()=>Quantities.Reserve(1000,300,701));}
    [Theory][InlineData(-1)][InlineData(1001)][InlineData(199)]public void Measured_stock_cannot_break_capacity_or_reservations(int level)=>Assert.Throws<RuleException>(()=>Quantities.Level(1000,200,level));
    [Fact]public void Actual_delivery_is_bounded_by_loaded_quantity(){Quantities.Delivery(1000,1000,600);Assert.Throws<RuleException>(()=>Quantities.Delivery(1000,600,601));}
    [Fact]public void Invoice_total_rounds_once_at_currency_precision()=>Assert.Equal(1200.13m,Quantities.Total(1000,1.200125m,0));
    [Fact]public void Partial_refund_keeps_invoice_total_and_balance_consistent(){var i=new Invoice{Total=1000,PaidAmount=400};i.PaidAmount-=100;i.CreditedAmount+=100;BillingService.Status(i);Assert.Equal(1000,i.Total);Assert.Equal(600,i.BalanceDue);Assert.Equal("Partially Paid",i.Status);}
    [Fact]public void Full_refund_has_no_payable_balance(){var i=new Invoice{Total=1000,CreditedAmount=1000};BillingService.Status(i);Assert.Equal(0,i.BalanceDue);Assert.Equal("Refunded",i.Status);}
    [Fact]public void Truck_fuel_is_not_implicitly_returned(){var d=new Delivery{LoadedLitres=1000,DeliveredLitres=600};Assert.Equal(400,d.AwaitingReturnLitres);d.ReturnedLitres=400;Assert.Equal(0,d.AwaitingReturnLitres);}
    [Fact]public void Warehouse_and_driver_scopes_are_enforced(){Assert.Throws<RuleException>(()=>Access.Warehouse(new("u",Roles.Warehouse,"a"),"b"));Assert.Throws<RuleException>(()=>Access.Delivery(new("driver-b",Roles.Driver),new Delivery{DriverId="driver-a"}));Access.Delivery(new("driver-a",Roles.Driver),new Delivery{DriverId="driver-a"});}
    [Fact]public void Customer_scope_does_not_accept_another_customer()=>Assert.Throws<RuleException>(()=>Access.Customer(new("u",Roles.Customer,CustomerId:"a"),"b"));
    [Fact]public void Delayed_partial_receipt_is_valid_after_a_later_delivery(){Assert.True(Quantities.Acknowledge(1000,0,600));Assert.False(Quantities.Acknowledge(1000,1000,600));}
    [Fact]public void Receipt_cannot_confirm_fuel_not_recorded_as_delivered()=>Assert.Throws<RuleException>(()=>Quantities.Acknowledge(600,0,1000));
    [Fact]public void Public_event_identifier_matches_the_durable_envelope(){var m=new DieselOrderPlaced(Guid.NewGuid().ToString(),"owner","Name","+96170123456",1000,"Beirut",DateTime.UtcNow,DateTime.UtcNow);var e=MessageEnvelope.Create(m);Assert.Equal(m.MessageId,e.MessageId);Assert.StartsWith("genpower.",MessageRoutes.For(e.MessageType));e.Validate();}

    [Fact]
    public void Delivery_pricing_uses_the_dispatch_pin_and_rounds_to_cents()
    {
        var distance = DieselDeliveryPricing.DistanceKilometres(33.9, 35.5, 34.0, 35.5);
        Assert.Equal(11.120m, distance);
        Assert.Equal(15.56m, DieselDeliveryPricing.Fee(10m, 0.50m, distance));
        Assert.Equal(10m, DieselDeliveryPricing.Fee(10m, 0.50m, 0m));
        Assert.Equal(10.01m, DieselDeliveryPricing.Fee(10m, 0.50m, 0.01m));
    }
}
