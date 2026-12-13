import type { InputHTMLAttributes } from 'react';
import styles from './TechnicalControls.module.css';

interface TechnicalInputProps extends InputHTMLAttributes<HTMLInputElement> {
  mono?: boolean;
}

export function TechnicalInput({ mono = false, className, ...rest }: TechnicalInputProps) {
  const classes = [styles.input, mono ? styles.mono : null, className].filter(Boolean).join(' ');
  return <input className={classes} data-numeric={mono ? 'true' : undefined} {...rest} />;
}
