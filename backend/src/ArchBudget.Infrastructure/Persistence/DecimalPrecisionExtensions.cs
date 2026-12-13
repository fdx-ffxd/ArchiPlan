using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence;

public static class DecimalPrecisionExtensions
{
    public static PropertyBuilder<decimal> HasRatePrecision(this PropertyBuilder<decimal> propertyBuilder)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);
        return propertyBuilder
            .HasPrecision(18, 6)
            .HasColumnType("numeric(18,6)");
    }
}
