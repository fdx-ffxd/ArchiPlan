import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import { createCatalogSubChapter, updateCatalogSubChapter } from '../../services/catalogService';
import type { CatalogChapter, CatalogSubChapter } from '../../types/catalog';
import styles from './CatalogForm.module.css';

interface SubChapterModalProps {
  parentChapter: CatalogChapter;
  editingSubChapter: CatalogSubChapter | null;
  onClose: () => void;
  onSaved: (message: string) => void;
}

export function SubChapterModal({
  parentChapter,
  editingSubChapter,
  onClose,
  onSaved,
}: SubChapterModalProps) {
  const [code, setCode] = useState(editingSubChapter?.code ?? '');
  const [name, setName] = useState(editingSubChapter?.name ?? '');
  const [description, setDescription] = useState(editingSubChapter?.description ?? '');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    if (!name.trim()) {
      setErrorMessage('El nombre del subrubro es obligatorio.');
      return;
    }

    setSaving(true);
    try {
      if (editingSubChapter) {
        await updateCatalogSubChapter(editingSubChapter.id, {
          name: name.trim(),
          description: description.trim() || null,
          sortOrder: editingSubChapter.sortOrder,
        });
        onSaved(`Subrubro ${editingSubChapter.code} actualizado.`);
      } else {
        const created = await createCatalogSubChapter({
          chapterId: parentChapter.id,
          code: code.trim() ? code.trim().toUpperCase() : null,
          name: name.trim(),
          description: description.trim() || null,
          sortOrder: parentChapter.subChapters.length + 1,
        });
        onSaved(`Subrubro ${created.code} creado correctamente.`);
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar el subrubro.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingSubChapter ? 'Editar Subrubro' : `Nuevo Subrubro en ${parentChapter.code}`}
      code={editingSubChapter ? editingSubChapter.code : `${parentChapter.code}.XX`}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="subchapter-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar'}
          </TechnicalButton>
        </>
      }
    >
      <form id="subchapter-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {!editingSubChapter ? (
          <FormField
            label="Código de subrubro (opcional, autogenerado si queda vacío)"
            htmlFor="subchapter-code"
            hint={`Debe iniciar con ${parentChapter.code}. (ej. ${parentChapter.code}.02).`}
          >
            <TechnicalInput
              id="subchapter-code"
              mono
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder={`${parentChapter.code}.02`}
            />
          </FormField>
        ) : null}

        <FormField label="Nombre del subrubro" htmlFor="subchapter-name" required>
          <TechnicalInput
            id="subchapter-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Ej. Aberturas de Aluminio DVH"
          />
        </FormField>

        <FormField label="Descripción técnica (opcional)" htmlFor="subchapter-description">
          <TechnicalTextarea
            id="subchapter-description"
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
