import type { ChangeEvent } from 'react';
import styles from './NumericInput.module.css';

interface NumericInputProps {
  id: string;
  value: string;
  onChange: (nextExactValue: string) => void;
  maxDecimals?: number;
  allowNegative?: boolean;
  prefix?: string;
  unit?: string;
  placeholder?: string;
  disabled?: boolean;
  ariaLabel?: string;
}

function normalizeDecimalCandidate(
  raw: string,
  maxDecimals: number,
  allowNegative: boolean,
): string | null {
  const normalized = raw.replace(/,/g, '.').trim();
  if (normalized === '') {
    return '';
  }

  if (normalized === '-' && allowNegative) {
    return '-';
  }

  const signPattern = allowNegative ? '-?' : '';
  const decimalPattern = maxDecimals > 0 ? `(?:\\.\\d{0,${maxDecimals}})?` : '';
  const regex = new RegExp(`^${signPattern}\\d*${decimalPattern}$`);

  if (!regex.test(normalized)) {
    return null;
  }

  if (normalized === '.' || normalized === '-.') {
    return normalized === '.' ? '0.' : '-0.';
  }

  return normalized;
}

export function NumericInput({
  id,
  value,
  onChange,
  maxDecimals = 4,
  allowNegative = false,
  prefix,
  unit,
  placeholder = '0.0000',
  disabled = false,
  ariaLabel,
}: NumericInputProps) {
  const handleChange = (event: ChangeEvent<HTMLInputElement>) => {
    const candidate = normalizeDecimalCandidate(
      event.target.value,
      maxDecimals,
      allowNegative,
    );

    if (candidate !== null) {
      onChange(candidate);
    }
  };

  return (
    <div className={styles.wrapper}>
      {prefix ? <span className={`${styles.adornment} ${styles.prefix}`}>{prefix}</span> : null}
      <input
        id={id}
        type="text"
        inputMode="decimal"
        autoComplete="off"
        spellCheck={false}
        data-numeric="true"
        className={styles.input}
        value={value}
        onChange={handleChange}
        placeholder={placeholder}
        disabled={disabled}
        aria-label={ariaLabel}
      />
      {unit ? <span className={`${styles.adornment} ${styles.unit}`}>{unit}</span> : null}
    </div>
  );
}
