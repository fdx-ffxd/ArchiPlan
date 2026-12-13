using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class AlphanumericCodeGeneratorTests
{
    [Fact]
    public void NextProjectCode_GeneratesSequentialCodeForYear()
    {
        var first = AlphanumericCodeGenerator.NextProjectCode(2026, []);
        var next = AlphanumericCodeGenerator.NextProjectCode(2026, ["PRY-2026-001", "PRY-2026-004", "PRY-2025-099"]);

        first.Should().Be("PRY-2026-001");
        next.Should().Be("PRY-2026-005");
    }

    [Fact]
    public void NextChapterSubChapterItemAndResourceCodes_FollowStrictHierarchy()
    {
        AlphanumericCodeGenerator.NextChapterCode(["R01", "R02"]).Should().Be("R03");
        AlphanumericCodeGenerator.NextSubChapterCode("R02", ["R02.01", "R02.03"]).Should().Be("R02.04");
        AlphanumericCodeGenerator.NextItemCode("R02.04", ["R02.04.001", "R02.04.002"]).Should().Be("R02.04.003");
        AlphanumericCodeGenerator.NextResourceCode(ResourceType.Material, ["MAT-0001", "MAT-0015"]).Should().Be("MAT-0016");
        AlphanumericCodeGenerator.NextResourceCode(ResourceType.Labor, []).Should().Be("MO-0001");
        AlphanumericCodeGenerator.NextResourceCode(ResourceType.Equipment, ["EQ-0009"]).Should().Be("EQ-0010");
        AlphanumericCodeGenerator.NextResourceCode(ResourceType.Subcontract, []).Should().Be("SC-0001");
    }

    [Fact]
    public void Validators_RejectMismatchedParentsAndPrefixes()
    {
        var badSub = () => AlphanumericCodeGenerator.ValidateSubChapterCode("R02.01", "R01");
        var badItem = () => AlphanumericCodeGenerator.ValidateItemCode("R01.02.001", "R01.01");
        var badResource = () => AlphanumericCodeGenerator.ValidateResourceCode("MO-0001", ResourceType.Material);

        badSub.Should().Throw<ArgumentException>().WithMessage("*no pertenece al rubro padre*");
        badItem.Should().Throw<ArgumentException>().WithMessage("*no pertenece al subrubro padre*");
        badResource.Should().Throw<ArgumentException>().WithMessage("*debe iniciar con 'MAT-'*");
    }
}
