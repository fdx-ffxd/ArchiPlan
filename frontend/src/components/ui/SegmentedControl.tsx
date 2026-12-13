import styles from './SegmentedControl.module.css';

interface SegmentedOption<T extends string> {
  value: T;
  label: string;
}

interface SegmentedControlProps<T extends string> {
  ariaLabel: string;
  options: readonly SegmentedOption<T>[];
  value: T;
  onChange: (nextValue: T) => void;
  roleMode?: 'group' | 'tablist';
}

export function SegmentedControl<T extends string>({
  ariaLabel,
  options,
  value,
  onChange,
  roleMode = 'group',
}: SegmentedControlProps<T>) {
  return (
    <div className={styles.group} role={roleMode} aria-label={ariaLabel}>
      {options.map((opt) => {
        const isActive = opt.value === value;
        return (
          <button
            key={opt.value}
            type="button"
            role={roleMode === 'tablist' ? 'tab' : undefined}
            aria-pressed={roleMode === 'group' ? isActive : undefined}
            aria-selected={roleMode === 'tablist' ? isActive : undefined}
            className={isActive ? `${styles.segment} ${styles.segmentActive}` : styles.segment}
            onClick={() => onChange(opt.value)}
          >
            {opt.label}
          </button>
        );
      })}
    </div>
  );
}
