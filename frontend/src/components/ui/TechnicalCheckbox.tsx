import { useEffect, useRef } from 'react';
import styles from './TechnicalCheckbox.module.css';

interface TechnicalCheckboxProps {
  id?: string;
  checked: boolean;
  indeterminate?: boolean;
  disabled?: boolean;
  ariaLabel?: string;
  label?: string;
  onChange: (checked: boolean) => void;
}

export function TechnicalCheckbox({
  id,
  checked,
  indeterminate = false,
  disabled = false,
  ariaLabel,
  label,
  onChange,
}: TechnicalCheckboxProps) {
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (inputRef.current) {
      inputRef.current.indeterminate = indeterminate && !checked;
    }
  }, [indeterminate, checked]);

  const input = (
    <input
      ref={inputRef}
      id={id}
      type="checkbox"
      className={styles.checkbox}
      checked={checked}
      disabled={disabled}
      aria-label={ariaLabel}
      onChange={(event) => onChange(event.target.checked)}
    />
  );

  if (!label) {
    return input;
  }

  return (
    <label className={`${styles.wrapper} ${disabled ? styles.wrapperDisabled : ''}`}>
      {input}
      <span className={styles.labelText}>{label}</span>
    </label>
  );
}
