import type { TextareaHTMLAttributes } from 'react';
import styles from './TechnicalControls.module.css';

interface TechnicalTextareaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  mono?: boolean;
}

export function TechnicalTextarea({ mono = false, className, ...rest }: TechnicalTextareaProps) {
  const classes = [styles.textarea, mono ? styles.mono : null, className]
    .filter(Boolean)
    .join(' ');
  return <textarea className={classes} {...rest} />;
}
