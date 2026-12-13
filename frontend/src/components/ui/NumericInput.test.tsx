import { fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import { NumericInput } from './NumericInput';

function NumericHarness({
  maxDecimals = 4,
  allowNegative = false,
}: {
  maxDecimals?: number;
  allowNegative?: boolean;
}) {
  const [value, setValue] = useState('');
  return (
    <NumericInput
      id="num-test"
      value={value}
      onChange={setValue}
      maxDecimals={maxDecimals}
      allowNegative={allowNegative}
      prefix="ARS"
      unit="m²"
      ariaLabel="Monto exacto"
    />
  );
}

describe('NumericInput', () => {
  it('mantiene decimales exactos sin redondeos ocultos y normaliza coma a punto', () => {
    render(<NumericHarness maxDecimals={4} />);

    const input = screen.getByLabelText('Monto exacto') as HTMLInputElement;

    fireEvent.change(input, { target: { value: '12345,6789' } });
    expect(input.value).toBe('12345.6789');

    // Rejects 5th decimal digit without silently rounding
    fireEvent.change(input, { target: { value: '12345.67895' } });
    expect(input.value).toBe('12345.6789');

    // Rejects alphabetic input
    fireEvent.change(input, { target: { value: '12345.67abc' } });
    expect(input.value).toBe('12345.6789');
  });

  it('soporta 6 decimales para coeficientes/índices y controla signo negativo', () => {
    const { rerender } = render(<NumericHarness maxDecimals={6} allowNegative={false} />);
    const input = screen.getByLabelText('Monto exacto') as HTMLInputElement;

    fireEvent.change(input, { target: { value: '-10.5' } });
    expect(input.value).toBe('');

    fireEvent.change(input, { target: { value: '1.123456' } });
    expect(input.value).toBe('1.123456');

    fireEvent.change(input, { target: { value: '1.1234567' } });
    expect(input.value).toBe('1.123456');

    rerender(<NumericHarness maxDecimals={6} allowNegative />);
    fireEvent.change(input, { target: { value: '-2.500000' } });
    expect(input.value).toBe('-2.500000');
  });
});
