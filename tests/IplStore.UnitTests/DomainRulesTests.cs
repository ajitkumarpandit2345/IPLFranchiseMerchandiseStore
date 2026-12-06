using FluentAssertions;
using IplStore.Domain;

namespace IplStore.UnitTests;

public class DomainRulesTests
{
    [Fact]
    public void DeductStock_AtBoundaryOfOne_ReachesZeroAndRejectsSecondDeduction()
    {
        var now = DateTimeOffset.UtcNow;
        var photo = new Product
        {
            Id = "kkr-signed-photo",
            Name = "KKR Signed Photo",
            PriceInr = 4999.00m,
            StockQuantity = 1,
            IsLimitedEdition = true
        };

        var oldStock = photo.DeductStock(1, now);
        oldStock.Should().Be(1);
        photo.StockQuantity.Should().Be(0);
        photo.GetStockStatus().Should().Be(StockStatus.OutOfStock);

        var act = () => photo.DeductStock(1, now);
        act.Should().Throw<CheckoutConflictException>()
            .Which.FailingLines.Should().ContainSingle(l => l.ProductId == "kkr-signed-photo");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void CartSetItem_BoundaryQuantities_AreAccepted(int qty)
    {
        var now = DateTimeOffset.UtcNow;
        var cart = Cart.CreateNew("asha", now);
        var product = new Product { Id = "csk-cap", Name = "CSK Cap", PriceInr = 499.00m, StockQuantity = 10 };

        cart.SetItem(product, qty, now);
        cart.Items.Should().ContainSingle(i => i.Quantity == qty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    public void CartSetItem_InvalidQuantities_ThrowValidationException(int qty)
    {
        var now = DateTimeOffset.UtcNow;
        var cart = Cart.CreateNew("asha", now);
        var product = new Product { Id = "csk-cap", Name = "CSK Cap", PriceInr = 499.00m, StockQuantity = 50 };

        var act = () => cart.SetItem(product, qty, now);
        act.Should().Throw<DomainValidationException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(199.999)]
    public void ValidateInr_InvalidAmounts_ThrowValidationException(decimal amount)
    {
        var act = () => PricingRules.ValidateInr(amount, "priceInr");
        act.Should().Throw<DomainValidationException>();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(499.00, 99.00)]
    [InlineData(998.99, 99.00)]
    [InlineData(999.00, 0)]
    [InlineData(10494.00, 0)]
    public void CalculateShipping_AppliesThresholdCorrectly(decimal subtotal, decimal expectedShipping)
    {
        PricingRules.CalculateShipping(subtotal).Should().Be(expectedShipping);
    }
}
