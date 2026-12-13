using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class BudgetVersionImmutabilityTests
{
    [Fact]
    public void BudgetSnapshotHasher_ComputesDeterministicSha256AcrossRepeatedCalls()
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var version = BudgetVersion.Create(
            tenantId,
            projectId,
            versionNumber: 1,
            BudgetVersionType.Base,
            baseVersionId: null,
            "ARS",
            "USD",
            DateTimeOffset.UtcNow);

        var hash1 = BudgetSnapshotHasher.ComputeSha256(version);
        var hash2 = BudgetSnapshotHasher.ComputeSha256(version);

        hash1.Should().HaveLength(64);
        hash1.Should().Be(hash2);
    }

    [Fact]
    public void BudgetVersion_EnsureMutable_ThrowsAfterIssueOrFreeze()
    {
        var version = BudgetVersion.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            BudgetVersionType.Base,
            null,
            "ARS",
            "USD",
            DateTimeOffset.UtcNow);

        version.IsMutable.Should().BeTrue();
        var hash = BudgetSnapshotHasher.ComputeSha256(version);
        version.Freeze(hash, DateTimeOffset.UtcNow);

        version.IsMutable.Should().BeFalse();
        var act = () => version.EnsureMutable();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*inmutable*");
    }

    [Fact]
    public void StudioProfile_ValidateLogo_RejectsDisallowedMimeAndOversizedFiles()
    {
        var badMime = () => StudioProfile.ValidateLogo("application/pdf", 1024);
        var tooLarge = () => StudioProfile.ValidateLogo("image/png", StudioProfile.MaxLogoSizeBytes + 1);

        badMime.Should().Throw<ArgumentException>();
        tooLarge.Should().Throw<ArgumentOutOfRangeException>();
    }
}
