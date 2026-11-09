using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using System.ComponentModel.DataAnnotations;

namespace GenPower.Tests;

public sealed class BillingTests
{
    [Theory]
    [InlineData(1000, 1100, 0.35, 35)]
    [InlineData(1000, 1000, 0.35, 0)]
    [InlineData(10, 10.1, 0.35, 0.04)]
    public void Metered_charge_uses_only_consumption(decimal previous, decimal current, decimal rate, decimal expected)
        => Assert.Equal(expected, BillingRules.Metered(previous, current, rate));

    [Theory]
    [InlineData(-1, 100, 0.35)]
    [InlineData(100, 99, 0.35)]
    [InlineData(100, 101, 0)]
    public void Invalid_meter_values_are_rejected(decimal previous, decimal current, decimal rate)
        => Assert.Throws<BusinessRuleException>(() => BillingRules.Metered(previous, current, rate));

    [Fact]
    public void Fixed_billing_does_not_require_a_reading() => Assert.Equal(50m, BillingRules.Fixed(50m));

    [Fact]
    public void Capacity_cannot_be_overallocated_or_negative()
    {
        BillingRules.CheckCapacity(100, 95, 5);
        Assert.Throws<BusinessRuleException>(() => BillingRules.CheckCapacity(100, 95, 10));
        Assert.Throws<BusinessRuleException>(() => BillingRules.CheckCapacity(100, 5, -10));
    }

    [Theory]
    [InlineData("Metered", 0.35, 50)]
    [InlineData("Fixed", 0.35, 50)]
    public void Plan_cannot_combine_both_billing_options(string type, decimal rate, decimal amount)
    {
        var plan = new PlanViewModel { Name = "Invalid mixed plan", BillingType = type, Amps = 5, PricePerKwh = rate, FixedMonthlyAmount = amount };
        Assert.False(Validator.TryValidateObject(plan, new ValidationContext(plan), [], true));
    }

    [Theory]
    [InlineData("2026-13")]
    [InlineData("2019-01")]
    [InlineData("2099-01")]
    public void Invalid_or_future_periods_are_rejected(string period)
        => Assert.Throws<BusinessRuleException>(() => BillingRules.ValidatePeriod(period));
}
