using ArchBudget.Domain.Common;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class MoneyRoundingTests
{
    [Theory]
    [InlineData("10.00005", "10.0001")]
    [InlineData("10.00004", "10.0000")]
    [InlineData("-10.00005", "-10.0001")]
    [InlineData("123.45675", "123.4568")]
    [InlineData("123.45685", "123.4569")]
    public void RoundAmount_UsesAwayFromZeroWithFourDecimals(string rawInput, string expectedOutput)
    {
        var input = decimal.Parse(rawInput, System.Globalization.CultureInfo.InvariantCulture);
        var expected = decimal.Parse(expectedOutput, System.Globalization.CultureInfo.InvariantCulture);

        var result = MoneyRounding.RoundAmount(input);

        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("1.005", "1.01")]
    [InlineData("1.015", "1.02")]
    [InlineData("-1.005", "-1.01")]
    [InlineData("2.505", "2.51")]
    public void RoundDisplay_UsesAwayFromZeroWithTwoDecimals(string rawInput, string expectedOutput)
    {
        var input = decimal.Parse(rawInput, System.Globalization.CultureInfo.InvariantCulture);
        var expected = decimal.Parse(expectedOutput, System.Globalization.CultureInfo.InvariantCulture);

        var result = MoneyRounding.RoundDisplay(input);

        result.Should().Be(expected);
    }

    [Fact]
    public void RoundRate_PreservesSixDecimalsAwayFromZero()
    {
        var result = MoneyRounding.RoundRate(1.1234565m);

        result.Should().Be(1.123457m);
    }

    [Fact]
    public void RoundQuantity_PreservesFourDecimalsAwayFromZero()
    {
        var result = MoneyRounding.RoundQuantity(3.14155m);

        result.Should().Be(3.1416m);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void Round_WhenDecimalsOutOfAllowedRange_ThrowsArgumentOutOfRangeException(int invalidDecimals)
    {
        var act = () => MoneyRounding.Round(10m, invalidDecimals);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Divide_WhenDivisorIsZero_ThrowsDivideByZeroException()
    {
        var act = () => MoneyRounding.Divide(100m, 0m, MoneyRounding.AmountDecimals);

        act.Should().Throw<DivideByZeroException>()
            .WithMessage("No se puede dividir por cero.");
    }

    [Fact]
    public void Divide_ComputesExactDecimalResultRoundedAwayFromZero()
    {
        var result = MoneyRounding.Divide(10m, 3m, MoneyRounding.AmountDecimals);

        result.Should().Be(3.3333m);
    }
}
