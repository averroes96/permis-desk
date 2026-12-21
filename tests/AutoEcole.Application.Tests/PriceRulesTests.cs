using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class PriceRulesTests
{
    private static EnrolmentPrice Price(long paid = 0, long extra = 0, long discount = 0, long current = 3400000, bool open = true)
    {
        return new EnrolmentPrice { ProgrammeMinor = 3400000, CurrentMinor = current, PaidMinor = paid, ExtraMinor = extra, DiscountMinor = discount, CanChange = open };
    }

    [Fact]
    public void A_price_must_be_above_what_was_paid_by_at_least_a_centime()
    {
        var price = Price(paid: 1000000);
        Assert.Equal(1000000, price.FloorMinor);
        Assert.Equal(new[] { "price.belowPaid" }, PriceRules.Validate(price, 1000000));
        Assert.Equal(new[] { "price.belowPaid" }, PriceRules.Validate(price, 999999));
        Assert.Empty(PriceRules.Validate(price, 1000001));
        Assert.Empty(PriceRules.Validate(price, 9000000));
    }

    [Fact]
    public void The_limit_counts_discounts_and_extra_charges_so_that_the_candidate_still_owes_something()
    {
        // Owes: price + extra - discount - paid. Still owing means price > paid + discount - extra.
        Assert.Equal(1100000, Price(paid: 1000000, extra: 200000, discount: 300000).FloorMinor);
        Assert.Equal(0, Price(paid: 100000, extra: 500000).FloorMinor);
        Assert.Equal(new[] { "price.invalid" }, PriceRules.Validate(Price(paid: 100000, extra: 500000), 0));
        Assert.Empty(PriceRules.Validate(Price(paid: 100000, extra: 500000), 1));
    }

    [Fact]
    public void A_price_that_cannot_exist_or_has_not_changed_is_refused()
    {
        Assert.Equal(new[] { "price.invalid" }, PriceRules.Validate(Price(), 0));
        Assert.Equal(new[] { "price.invalid" }, PriceRules.Validate(Price(), -5));
        Assert.Equal(new[] { "price.same" }, PriceRules.Validate(Price(), 3400000));
    }

    [Fact]
    public void A_finished_course_has_no_price_to_change()
    {
        Assert.Equal(new[] { "price.closed" }, PriceRules.Validate(Price(open: false), 4000000));
        Assert.Equal(new[] { "price.closed" }, PriceRules.Validate(Price(open: false), 0));
    }

    [Fact]
    public void The_balance_follows_the_price_by_the_same_amount()
    {
        var price = Price(paid: 1000000);
        price.BalanceMinor = 2400000;
        Assert.Equal(3000000, price.BalanceAt(4000000));
        Assert.Equal(1500000, price.BalanceAt(2500000));
        Assert.Equal(2400000, price.BalanceAt(3400000));
    }
}
