using ArchBudget.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class DecimalPrecisionConventionTests
{
    private sealed class PrecisionSampleEntity
    {
        public int Id { get; set; }
        public decimal StandardAmount { get; set; }
        public decimal ExchangeRate { get; set; }
    }

    private sealed class PrecisionProbeDbContext(DbContextOptions<ArchBudgetDbContext> options)
        : ArchBudgetDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<PrecisionSampleEntity>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.ExchangeRate).HasRatePrecision();
            });
        }
    }

    [Fact]
    public void ConfigureConventions_MapsDecimalToNumeric18_4ByDefaultAndAllowsOverrideToNumeric18_6()
    {
        var options = new DbContextOptionsBuilder<ArchBudgetDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=probe;Username=probe;Password=probe")
            .Options;

        using var dbContext = new PrecisionProbeDbContext(options);

        var entityType = dbContext.Model.FindEntityType(typeof(PrecisionSampleEntity));
        entityType.Should().NotBeNull();

        var amountProperty = entityType!.FindProperty(nameof(PrecisionSampleEntity.StandardAmount));
        amountProperty.Should().NotBeNull();
        amountProperty!.GetPrecision().Should().Be(18);
        amountProperty.GetScale().Should().Be(4);
        amountProperty.GetColumnType().Should().Be("numeric(18,4)");

        var rateProperty = entityType.FindProperty(nameof(PrecisionSampleEntity.ExchangeRate));
        rateProperty.Should().NotBeNull();
        rateProperty!.GetPrecision().Should().Be(18);
        rateProperty.GetScale().Should().Be(6);
        rateProperty.GetColumnType().Should().Be("numeric(18,6)");
    }
}
