import { fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import { TechnicalModal } from './TechnicalModal';

function ModalHarness() {
  const [open, setOpen] = useState(false);

  return (
    <div>
      <button type="button" onClick={() => setOpen(true)}>
        Abrir modal técnico
      </button>
      {open ? (
        <TechnicalModal
          title="Parámetros de Obra"
          code="MOD-TEST"
          onClose={() => setOpen(false)}
          footer={
            <button type="button" onClick={() => setOpen(false)}>
              Aceptar
            </button>
          }
        >
          <input aria-label="Campo técnico" />
        </TechnicalModal>
      ) : null}
    </div>
  );
}

describe('TechnicalModal', () => {
  it('gestiona apertura accesible, ciclo de foco interno y cierre con Escape restaurando el foco', () => {
    render(<ModalHarness />);

    const trigger = screen.getByRole('button', { name: 'Abrir modal técnico' });
    trigger.focus();
    fireEvent.click(trigger);

    const dialog = screen.getByRole('dialog', { name: 'Parámetros de Obra' });
    expect(dialog).toHaveAttribute('aria-modal', 'true');

    const closeButton = screen.getByRole('button', { name: 'Cerrar ventana' });
    const acceptButton = screen.getByRole('button', { name: 'Aceptar' });

    expect(document.activeElement).toBe(closeButton);

    // Shift+Tab from first focusable wraps to last focusable inside modal
    fireEvent.keyDown(document, { key: 'Tab', shiftKey: true });
    expect(document.activeElement).toBe(acceptButton);

    // Tab from last focusable wraps back to first focusable inside modal
    fireEvent.keyDown(document, { key: 'Tab' });
    expect(document.activeElement).toBe(closeButton);

    // Escape closes modal and restores focus to trigger
    fireEvent.keyDown(document, { key: 'Escape' });
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(document.activeElement).toBe(trigger);
  });
});
