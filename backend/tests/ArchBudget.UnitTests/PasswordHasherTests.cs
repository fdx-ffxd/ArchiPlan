using ArchBudget.Infrastructure.Security;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_GeneratesUniqueSaltedHashesAndVerifiesCorrectPassword()
    {
        var hash1 = _hasher.Hash("ArquiSegura2026!");
        var hash2 = _hasher.Hash("ArquiSegura2026!");

        hash1.Should().NotBe("ArquiSegura2026!");
        hash1.Should().NotBe(hash2);
        _hasher.Verify("ArquiSegura2026!", hash1).Should().BeTrue();
        _hasher.Verify("ArquiSegura2026!", hash2).Should().BeTrue();
    }

    [Fact]
    public void Verify_WhenPasswordIsIncorrectOrHashIsMalformed_ReturnsFalse()
    {
        var hash = _hasher.Hash("ArquiSegura2026!");

        _hasher.Verify("ClaveIncorrecta!", hash).Should().BeFalse();
        _hasher.Verify("ArquiSegura2026!", "invalid-hash").Should().BeFalse();
        _hasher.Verify("", hash).Should().BeFalse();
    }

    [Fact]
    public void Hash_WhenPasswordIsEmpty_ThrowsArgumentException()
    {
        var act = () => _hasher.Hash("   ");

        act.Should().Throw<ArgumentException>();
    }
}
