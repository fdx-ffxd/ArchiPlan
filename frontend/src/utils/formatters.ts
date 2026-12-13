import type { CurrencyDisplayMode } from '../types/budget';

const numberFormatterCache = new Map<string, Intl.NumberFormat>();

function getNumberFormatter(minDecimals: number, maxDecimals: number): Intl.NumberFormat {
  const key = `${minDecimals}:${maxDecimals}`;
  let formatter = numberFormatterCache.get(key);
  if (!formatter) {
    formatter = new Intl.NumberFormat('es-AR', {
      minimumFractionDigits: minDecimals,
      maximumFractionDigits: maxDecimals,
    });
    numberFormatterCache.set(key, formatter);
  }
  return formatter;
}

export function formatNumber(value: number, decimals = 2): string {
  return getNumberFormatter(decimals, decimals).format(value);
}

export function formatRangeNumber(value: number, minDecimals = 4, maxDecimals = 6): string {
  return getNumberFormatter(minDecimals, maxDecimals).format(value);
}

export function formatMoney(value: number, currency: string, decimals = 2): string {
  return `${currency} ${formatNumber(value, decimals)}`;
}

export function formatPercent(value: number, decimals = 2): string {
  return `${formatNumber(value, decimals)}%`;
}

export function formatSignedPercent(value: number, decimals = 2): string {
  return `${value >= 0 ? '+' : ''}${formatPercent(value, decimals)}`;
}

export function formatCurrencyDisplay(
  primary: number,
  secondary: number,
  baseCurrencyCode: string,
  secondaryCurrencyCode: string,
  mode: CurrencyDisplayMode,
): string {
  if (mode === 'FOREIGN') {
    return formatMoney(secondary, secondaryCurrencyCode);
  }
  if (mode === 'DUAL') {
    return `${formatMoney(primary, baseCurrencyCode)} | ${formatMoney(secondary, secondaryCurrencyCode)}`;
  }
  return formatMoney(primary, baseCurrencyCode);
}
