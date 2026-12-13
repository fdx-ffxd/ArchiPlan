using System.Globalization;
using System.Text.RegularExpressions;
using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.ValueObjects;

public sealed partial record Money
{
    public decimal Amount { get; }
    public string CurrencyCode { get; }

    private Money(decimal amount, string currencyCode)
    {
        Amount = amount;
        CurrencyCode = currencyCode;
    }

    public static Money Create(decimal amount, string currencyCode)
    {
        var normalizedCurrency = NormalizeCurrencyCode(currencyCode);
        return new Money(MoneyRounding.RoundAmount(amount), normalizedCurrency);
    }

    public static Money Zero(string currencyCode) => Create(0m, currencyCode);

    public Money Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);
        EnsureSameCurrency(other);
        return new Money(MoneyRounding.RoundAmount(Amount + other.Amount), CurrencyCode);
    }

    public Money Subtract(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);
        EnsureSameCurrency(other);
        return new Money(MoneyRounding.RoundAmount(Amount - other.Amount), CurrencyCode);
    }

    public Money Multiply(decimal factor)
    {
        return new Money(MoneyRounding.RoundAmount(Amount * factor), CurrencyCode);
    }

    public Money Divide(decimal divisor)
    {
        if (divisor == 0m)
        {
            throw new DivideByZeroException("No se puede dividir un monto por cero.");
        }

        return new Money(MoneyRounding.Divide(Amount, divisor, MoneyRounding.AmountDecimals), CurrencyCode);
    }

    public Money ConvertTo(string targetCurrencyCode, decimal exchangeRate)
    {
        var normalizedTarget = NormalizeCurrencyCode(targetCurrencyCode);

        if (exchangeRate <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exchangeRate),
                exchangeRate,
                "El tipo de cambio debe ser mayor a cero.");
        }

        var normalizedRate = MoneyRounding.RoundRate(exchangeRate);
        var convertedAmount = MoneyRounding.RoundAmount(Amount * normalizedRate);
        return new Money(convertedAmount, normalizedTarget);
    }

    public decimal RoundToDisplay() => MoneyRounding.RoundDisplay(Amount);

    public static Money operator +(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.Add(right);
    }

    public static Money operator -(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.Subtract(right);
    }

    public static Money operator *(Money left, decimal factor)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.Multiply(factor);
    }

    public static Money operator /(Money left, decimal divisor)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.Divide(divisor);
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{CurrencyCode} {Amount:F4}");

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(CurrencyCode, other.CurrencyCode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"No se pueden operar montos en monedas distintas ({CurrencyCode} y {other.CurrencyCode}).");
        }
    }

    private static string NormalizeCurrencyCode(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            throw new ArgumentException("El código de moneda es obligatorio.", nameof(currencyCode));
        }

        var normalized = currencyCode.Trim().ToUpperInvariant();
        if (!CurrencyCodeRegex().IsMatch(normalized))
        {
            throw new ArgumentException(
                $"El código de moneda '{currencyCode}' no es válido. Debe tener exactamente 3 letras ISO.",
                nameof(currencyCode));
        }

        return normalized;
    }

    [GeneratedRegex("^[A-Z]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex CurrencyCodeRegex();
}
