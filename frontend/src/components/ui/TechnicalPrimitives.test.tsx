import { fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { FormField } from './FormField';
import { SegmentedControl } from './SegmentedControl';
import { TechnicalButton } from './TechnicalButton';
import { TechnicalInput } from './TechnicalInput';
import { TechnicalModal } from './TechnicalModal';
import { TechnicalSelect } from './TechnicalSelect';
import { TechnicalTextarea } from './TechnicalTextarea';

function SegmentedHarness() {
  const [val, setVal] = useState<'ARS' | 'USD' | 'DUAL'>('ARS');
  return (
    <SegmentedControl
      ariaLabel="Selector de moneda"
      value={val}
      onChange={setVal}
      options={[
        { value: 'ARS', label: 'ARS' },
        { value: 'USD', label: 'USD' },
        { value: 'DUAL', label: 'Vista Dual' },
      ]}
    />
  );
}

describe('UI-01 Technical Primitives & ArchiPlan Design System', () => {
  it('renderiza TechnicalButton en variantes primary/secondary/ghost/danger y respeta disabled', () => {
    const onClick = vi.fn();
    render(
      <div>
        <TechnicalButton variant="primary" size="md" onClick={onClick}>
          Guardar
        </TechnicalButton>
        <TechnicalButton variant="secondary" size="sm">
          Cancelar
        </TechnicalButton>
        <TechnicalButton variant="ghost" size="lg">
          Opciones
        </TechnicalButton>
        <TechnicalButton variant="danger" disabled>
          Eliminar
        </TechnicalButton>
      </div>,
    );

    fireEvent.click(screen.getByRole('button', { name: 'Guardar' }));
    expect(onClick).toHaveBeenCalledTimes(1);
    expect(screen.getByRole('button', { name: 'Eliminar' })).toBeDisabled();
  });

  it('renderiza FormField con TechnicalInput, TechnicalSelect y TechnicalTextarea accesibles', () => {
    const onSelectChange = vi.fn();
    render(
      <div>
        <FormField
          label="Código de obra"
          htmlFor="code-in"
          required
          hint="Formato PRY-YYYY-NNN"
        >
          <TechnicalInput id="code-in" mono defaultValue="PRY-2026-001" />
        </FormField>

        <FormField label="Tipología" htmlFor="typ-sel" error="Campo obligatorio">
          <TechnicalSelect id="typ-sel" defaultValue="HUMEDA" onChange={onSelectChange}>
            <option value="HUMEDA">Obra Húmeda</option>
            <option value="METAL">Obra en Metal</option>
          </TechnicalSelect>
        </FormField>

        <FormField label="Observaciones" htmlFor="obs-txt">
          <TechnicalTextarea id="obs-txt" placeholder="Notas técnicas..." />
        </FormField>
      </div>,
    );

    const codeInput = screen.getByLabelText(/Código de obra/i);
    expect(codeInput).toHaveAttribute('data-numeric', 'true');
    expect(screen.getByText('Formato PRY-YYYY-NNN')).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('Campo obligatorio');

    fireEvent.change(screen.getByLabelText('Tipología'), { target: { value: 'METAL' } });
    expect(onSelectChange).toHaveBeenCalledTimes(1);
    expect(screen.getByPlaceholderText('Notas técnicas...')).toBeInTheDocument();
  });

  it('conmuta opciones en SegmentedControl actualizando aria-pressed', () => {
    render(<SegmentedHarness />);

    const arsBtn = screen.getByRole('button', { name: 'ARS' });
    const usdBtn = screen.getByRole('button', { name: 'USD' });

    expect(arsBtn).toHaveAttribute('aria-pressed', 'true');
    expect(usdBtn).toHaveAttribute('aria-pressed', 'false');

    fireEvent.click(usdBtn);
    expect(arsBtn).toHaveAttribute('aria-pressed', 'false');
    expect(usdBtn).toHaveAttribute('aria-pressed', 'true');
  });

  it('usa botón discreto × en TechnicalModal sin texto aparatoso ESC · CERRAR', () => {
    const onClose = vi.fn();
    render(
      <TechnicalModal title="Configuración ArchiPlan" code="CFG-01" onClose={onClose}>
        <p>Contenido del modal</p>
      </TechnicalModal>,
    );

    expect(screen.queryByText(/ESC · CERRAR/i)).not.toBeInTheDocument();
    const closeBtn = screen.getByRole('button', { name: 'Cerrar ventana' });
    expect(closeBtn).toHaveTextContent('×');
    fireEvent.click(closeBtn);
    expect(onClose).toHaveBeenCalledTimes(1);
  });
});
