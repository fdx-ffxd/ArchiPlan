namespace ArchBudget.Domain.Common;

public static class MoneyRounding
{
    public const int DisplayDecimals = 2;
    public const int AmountDecimals = 4;
    public const int QuantityDecimals = 4;
    public const int RateDecimals = 6;

    public static decimal RoundCurrency(decimal value) => Round(value, AmountDecimals);

    public static decimal RoundAmount(decimal value) => RoundCurrency(value);

    /// <summary>
    /// Política comercial única de importes visibles (APU, subtotales, totales, PDFs y Excel):
    /// 2 decimales con <see cref="MidpointRounding.AwayFromZero"/>.
    /// </summary>
    public static decimal RoundMoney(decimal value) => Round(value, DisplayDecimals);

    public static decimal RoundQuantity(decimal value) => Round(value, QuantityDecimals);

    public static decimal RoundRate(decimal value) => Round(value, RateDecimals);

    public static decimal RoundDisplay(decimal value) => Round(value, DisplayDecimals);

    public static decimal RoundPercentage(decimal value) => Round(value, AmountDecimals);

    public static decimal Round(decimal value, int decimals)
    {
        if (decimals < 0 || decimals > RateDecimals)
        {
            throw new ArgumentOutOfRangeException(
                nameof(decimals),
                decimals,
                $"La cantidad de decimales debe estar entre 0 y {RateDecimals}.");
        }

        return decimal.Round(value, decimals, MidpointRounding.AwayFromZero);
    }

    public static decimal Divide(decimal dividend, decimal divisor, int decimals)
    {
        if (divisor == 0m)
        {
            throw new DivideByZeroException("No se puede dividir por cero.");
        }

        return Round(dividend / divisor, decimals);
    }
}
