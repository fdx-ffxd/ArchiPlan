using ArchBudget.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class AlphanumericCodeTests
{
    [Theory]
    [InlineData("PRY-2026-001", AlphanumericCodeLevel.Project)]
    [InlineData("R01", AlphanumericCodeLevel.Category)]
    [InlineData("R99", AlphanumericCodeLevel.Category)]
    [InlineData("R01.01", AlphanumericCodeLevel.Subcategory)]
    [InlineData("R01.01.001", AlphanumericCodeLevel.Item)]
    [InlineData("MAT-0001", AlphanumericCodeLevel.Resource)]
    [InlineData("MO-0012", AlphanumericCodeLevel.Resource)]
    [InlineData("EQ-0100", AlphanumericCodeLevel.Resource)]
    [InlineData("SC-9999", AlphanumericCodeLevel.Resource)]
    public void Create_WithValidCodeForLevel_Succeeds(string rawCode, AlphanumericCodeLevel level)
    {
        var code = AlphanumericCode.Create(rawCode, level);

        code.Value.Should().Be(rawCode);
        code.Level.Should().Be(level);
        code.ToString().Should().Be(rawCode);
    }

    [Theory]
    [InlineData("", AlphanumericCodeLevel.Project)]
    [InlineData("PRY-2026-000", AlphanumericCodeLevel.Project)]
    [InlineData("R00", AlphanumericCodeLevel.Category)]
    [InlineData("R01.00", AlphanumericCodeLevel.Subcategory)]
    [InlineData("R01.01.000", AlphanumericCodeLevel.Item)]
    [InlineData("MAT-0000", AlphanumericCodeLevel.Resource)]
    [InlineData("XX-0001", AlphanumericCodeLevel.Resource)]
    [InlineData("R01", AlphanumericCodeLevel.Subcategory)]
    public void Create_WithInvalidCode_ThrowsArgumentException(string invalidCode, AlphanumericCodeLevel level)
    {
        var act = () => AlphanumericCode.Create(invalidCode, level);

        act.Should().Throw<ArgumentException>();
    }
}
