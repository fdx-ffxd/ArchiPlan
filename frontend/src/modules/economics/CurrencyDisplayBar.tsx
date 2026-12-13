import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import type { CurrencyDisplayMode } from '../../types/budget';
import { formatRangeNumber } from '../../utils/formatters';
import styles from './CurrencyDisplayBar.module.css';

interface CurrencyDisplayBarProps {
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  appliedExchangeRateValue: number;
  appliedExchangeRateDate: string;
  appliedExchangeRateType: string;
  mode: CurrencyDisplayMode;
  onModeChange: (mode: CurrencyDisplayMode) => void;
  canChangeRate?: boolean;
  onRequestChangeRate?: () => void;
  embedded?: boolean;
}

export function CurrencyDisplayBar({
  baseCurrencyCode,
  secondaryCurrencyCode,
  appliedExchangeRateValue,
  appliedExchangeRateDate,
  appliedExchangeRateType,
  mode,
  onModeChange,
  canChangeRate = false,
  onRequestChangeRate,
  embedded = false,
}: CurrencyDisplayBarProps) {
  const formattedRate = formatRangeNumber(appliedExchangeRateValue);

  const content = (
    <>
      <div className={styles.modeGroup}>
        <SegmentedControl
          ariaLabel="Modo de visualización de moneda"
          value={mode}
          onChange={onModeChange}
          options={[
            { value: 'LOCAL', label: `Moneda Local (${baseCurrencyCode})` },
            { value: 'FOREIGN', label: `Moneda Extranjera (${secondaryCurrencyCode})` },
            { value: 'DUAL', label: 'Vista Dual' },
          ]}
        />
      </div>

      <div className={styles.rateBlock}>
        <span className={styles.rateSummary}>
          <span>
            TC 1 {secondaryCurrencyCode} = {formattedRate} {baseCurrencyCode}
          </span>
          <span className={styles.dot} aria-hidden="true">
            ·
          </span>
          <span>Tipo: {appliedExchangeRateType}</span>
          <span className={styles.dot} aria-hidden="true">
            ·
          </span>
          <span>Fecha: {appliedExchangeRateDate}</span>
        </span>
        {canChangeRate && onRequestChangeRate ? (
          <TechnicalButton variant="secondary" size="sm" onClick={onRequestChangeRate}>
            Cambiar TC
          </TechnicalButton>
        ) : null}
      </div>
    </>
  );

  if (embedded) {
    return (
      <div className={styles.embedded} role="region" aria-label="Control bimonetario y tipo de cambio">
        {content}
      </div>
    );
  }

  return (
    <div className={styles.bar} role="region" aria-label="Control bimonetario y tipo de cambio">
      {content}
    </div>
  );
}
