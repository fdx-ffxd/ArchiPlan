using ArchBudget.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class MoneyTests
{
    [Fact]
    public void Create_NormalizesCurrencyAndRoundsToFourDecimals()
    {
        var money = Money.Create(150.12345m, " ars ");

        money.Amount.Should().Be(150.1235m);
        money.CurrencyCode.Should().Be("ARS");
        money.ToString().Should().Be("ARS 150.1235");
    }

    [Fact]
    public void Zero_ReturnsZeroAmountWithNormalizedCurrency()
    {
        var zero = Money.Zero("usd");

        zero.Amount.Should().Be(0m);
        zero.CurrencyCode.Should().Be("USD");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AR")]
    [InlineData("ARSS")]
    [InlineData("12A")]
    public void Create_WhenCurrencyCodeIsInvalid_ThrowsArgumentException(string invalidCurrency)
    {
        var act = () => Money.Create(10m, invalidCurrency);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AddAndSubtract_WithSameCurrency_ReturnsExactDecimalResults()
    {
        var a = Money.Create(100.1234m, "ARS");
        var b = Money.Create(50.8766m, "ARS");

        var sum = a + b;
        var diff = a - b;

        sum.Amount.Should().Be(151.0000m);
        sum.CurrencyCode.Should().Be("ARS");
        diff.Amount.Should().Be(49.2468m);
        diff.CurrencyCode.Should().Be("ARS");
    }

    [Fact]
    public void Add_WithDifferentCurrencies_ThrowsInvalidOperationException()
    {
        var ars = Money.Create(100m, "ARS");
        var usd = Money.Create(10m, "USD");

        var act = () => ars + usd;

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*monedas distintas*");
    }

    [Fact]
    public void Subtract_WithDifferentCurrencies_ThrowsInvalidOperationException()
    {
        var ars = Money.Create(100m, "ARS");
        var usd = Money.Create(10m, "USD");

        var act = () => ars - usd;

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*monedas distintas*");
    }

    [Fact]
    public void MultiplyAndDivide_ReturnExactRoundedAmounts()
    {
        var baseAmount = Money.Create(100m, "USD");

        var multiplied = baseAmount * 1.155555m;
        var divided = baseAmount / 3m;

        multiplied.Amount.Should().Be(115.5555m);
        divided.Amount.Should().Be(33.3333m);
        divided.RoundToDisplay().Should().Be(33.33m);
    }

    [Fact]
    public void Divide_ByZero_ThrowsDivideByZeroException()
    {
        var amount = Money.Create(100m, "ARS");

        var act = () => amount / 0m;

        act.Should().Throw<DivideByZeroException>()
            .WithMessage("No se puede dividir un monto por cero.");
    }

    [Fact]
    public void ConvertTo_AppliesSixDecimalRateAndRoundsAmountToFourDecimals()
    {
        var usd = Money.Create(100m, "USD");

        var ars = usd.ConvertTo("ARS", 1185.1234565m);

        ars.CurrencyCode.Should().Be("ARS");
        ars.Amount.Should().Be(118512.3457m);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-100")]
    public void ConvertTo_WhenExchangeRateIsNonPositive_ThrowsArgumentOutOfRangeException(string rawRate)
    {
        var rate = decimal.Parse(rawRate, System.Globalization.CultureInfo.InvariantCulture);
        var usd = Money.Create(100m, "USD");

        var act = () => usd.ConvertTo("ARS", rate);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
