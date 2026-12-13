import { describe, expect, it } from 'vitest';
import {
  formatCurrencyDisplay,
  formatMoney,
  formatNumber,
  formatPercent,
  formatRangeNumber,
  formatSignedPercent,
} from './formatters';

describe('formatters (es-AR)', () => {
  it('formatea montos, cantidades, tasas y porcentajes con separador de miles . y decimal ,', () => {
    expect(formatMoney(13833720, 'ARS')).toBe('ARS 13.833.720,00');
    expect(formatMoney(417.84, 'USD')).toBe('USD 417,84');
    expect(formatMoney(-14931000.07, 'ARS')).toBe('ARS -14.931.000,07');
    expect(formatNumber(51313.5, 2)).toBe('51.313,50');
    expect(formatNumber(15, 4)).toBe('15,0000');
    expect(formatRangeNumber(1200, 4, 6)).toBe('1.200,0000');
    expect(formatRangeNumber(1200.123456, 4, 6)).toBe('1.200,123456');
    expect(formatPercent(22.36)).toBe('22,36%');
    expect(formatPercent(33.3333, 2)).toBe('33,33%');
    expect(formatSignedPercent(12.5)).toBe('+12,50%');
    expect(formatSignedPercent(-3.2)).toBe('-3,20%');
  });

  it('formatea visualización bimonetaria LOCAL, FOREIGN y DUAL', () => {
    expect(formatCurrencyDisplay(1200000, 1000, 'ARS', 'USD', 'LOCAL')).toBe('ARS 1.200.000,00');
    expect(formatCurrencyDisplay(1200000, 1000, 'ARS', 'USD', 'FOREIGN')).toBe('USD 1.000,00');
    expect(formatCurrencyDisplay(1200000, 1000, 'ARS', 'USD', 'DUAL')).toBe(
      'ARS 1.200.000,00 | USD 1.000,00',
    );
  });
});
