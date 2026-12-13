import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import { createCatalogChapter, updateCatalogChapter } from '../../services/catalogService';
import type { CatalogChapter } from '../../types/catalog';
import styles from './CatalogForm.module.css';

interface ChapterModalProps {
  templateId: string;
  editingChapter: CatalogChapter | null;
  nextSortOrder: number;
  onClose: () => void;
  onSaved: (message: string) => void;
}

export function ChapterModal({
  templateId,
  editingChapter,
  nextSortOrder,
  onClose,
  onSaved,
}: ChapterModalProps) {
  const [code, setCode] = useState(editingChapter?.code ?? '');
  const [name, setName] = useState(editingChapter?.name ?? '');
  const [description, setDescription] = useState(editingChapter?.description ?? '');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    if (!name.trim()) {
      setErrorMessage('El nombre del rubro es obligatorio.');
      return;
    }

    setSaving(true);
    try {
      if (editingChapter) {
        await updateCatalogChapter(editingChapter.id, {
          name: name.trim(),
          description: description.trim() || null,
          sortOrder: editingChapter.sortOrder,
        });
        onSaved(`Rubro ${editingChapter.code} actualizado.`);
      } else {
        const created = await createCatalogChapter({
          templateId,
          code: code.trim() ? code.trim().toUpperCase() : null,
          name: name.trim(),
          description: description.trim() || null,
          sortOrder: nextSortOrder,
        });
        onSaved(`Rubro ${created.code} creado correctamente.`);
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar el rubro.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingChapter ? 'Editar Rubro' : 'Nuevo Rubro'}
      code={editingChapter ? editingChapter.code : 'RXX'}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="chapter-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar'}
          </TechnicalButton>
        </>
      }
    >
      <form id="chapter-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {!editingChapter ? (
          <FormField
            label="Código de rubro (opcional, autogenerado si queda vacío)"
            htmlFor="chapter-code"
            hint="Formato estricto R01..R99."
          >
            <TechnicalInput
              id="chapter-code"
              mono
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="Ej. R12"
            />
          </FormField>
        ) : null}

        <FormField label="Nombre del rubro" htmlFor="chapter-name" required>
          <TechnicalInput
            id="chapter-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Ej. Carpinterías Exteriores"
          />
        </FormField>

        <FormField label="Descripción técnica (opcional)" htmlFor="chapter-description">
          <TechnicalTextarea
            id="chapter-description"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </FormField>

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </form>
    </TechnicalModal>
  );
}
