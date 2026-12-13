import { useEffect, useState, type ChangeEvent, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import {
  fetchStudioProfile,
  updateStudioProfile,
  uploadStudioLogo,
} from '../../services/projectService';
import styles from './ProjectForm.module.css';

interface StudioProfileModalProps {
  onClose: () => void;
  onSaved: (message: string) => void;
}

export function StudioProfileModal({ onClose, onSaved }: StudioProfileModalProps) {
  const [studioName, setStudioName] = useState('');
  const [professionalLicense, setProfessionalLicense] = useState('');
  const [address, setAddress] = useState('');
  const [phone, setPhone] = useState('');
  const [email, setEmail] = useState('');
  const [defaultPaymentTerms, setDefaultPaymentTerms] = useState('');
  const [defaultExclusions, setDefaultExclusions] = useState('');
  const [defaultFooterText, setDefaultFooterText] = useState('');
  const [logoStatus, setLogoStatus] = useState<string>('Sin logotipo cargado');

  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    void fetchStudioProfile()
      .then((profile) => {
        setStudioName(profile.studioName);
        setProfessionalLicense(profile.professionalLicense ?? '');
        setAddress(profile.address ?? '');
        setPhone(profile.phone ?? '');
        setEmail(profile.email ?? '');
        setDefaultPaymentTerms(profile.defaultPaymentTerms ?? '');
        setDefaultExclusions(profile.defaultExclusions ?? '');
        setDefaultFooterText(profile.defaultFooterText ?? '');
        setLogoStatus(
          profile.hasLogo
            ? `Cargado: ${profile.logoFileName ?? 'logo'} (${profile.logoContentType ?? ''})`
            : 'Sin logotipo cargado',
        );
      })
      .catch((error) => {
        setErrorMessage(
          error instanceof ApiError ? error.message : 'No fue posible cargar el perfil del estudio.',
        );
      });
  }, []);

  const handleLogoFileChange = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file) {
      return;
    }
    setErrorMessage(null);
    setSaving(true);
    try {
      const updated = await uploadStudioLogo(file);
      setLogoStatus(
        `Cargado: ${updated.logoFileName ?? file.name} (${updated.logoContentType ?? file.type})`,
      );
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al subir logotipo.');
    } finally {
      setSaving(false);
    }
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);
    if (!studioName.trim()) {
      setErrorMessage('El nombre del estudio es obligatorio.');
      return;
    }

    setSaving(true);
    try {
      await updateStudioProfile({
        studioName: studioName.trim(),
        professionalLicense: professionalLicense.trim() || null,
        address: address.trim() || null,
        phone: phone.trim() || null,
        email: email.trim() || null,
        defaultPaymentTerms: defaultPaymentTerms.trim() || null,
        defaultExclusions: defaultExclusions.trim() || null,
        defaultFooterText: defaultFooterText.trim() || null,
      });
      onSaved('Configuración comercial y membrete del estudio actualizados.');
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar perfil.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title="Configuración Comercial del Estudio"
      code="STUDIO"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="studio-profile-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar configuración'}
          </TechnicalButton>
        </>
      }
    >
      <form id="studio-profile-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        <div className={styles.rowTwo}>
          <FormField label="Nombre del estudio" htmlFor="st-name" required>
            <TechnicalInput
              id="st-name"
              value={studioName}
              onChange={(e) => setStudioName(e.target.value)}
            />
          </FormField>
          <FormField label="Matrícula / Registro profesional" htmlFor="st-license">
            <TechnicalInput
              id="st-license"
              value={professionalLicense}
              onChange={(e) => setProfessionalLicense(e.target.value)}
              placeholder="Ej. CPAU N° 28412"
            />
          </FormField>
        </div>

        <div className={styles.rowTwo}>
          <FormField label="Teléfono" htmlFor="st-phone">
            <TechnicalInput
              id="st-phone"
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
            />
          </FormField>
          <FormField label="Correo del estudio" htmlFor="st-email">
            <TechnicalInput
              id="st-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
          </FormField>
        </div>

        <FormField label="Dirección" htmlFor="st-address">
          <TechnicalInput
            id="st-address"
            value={address}
            onChange={(e) => setAddress(e.target.value)}
          />
        </FormField>

        <FormField
          label="Logotipo del estudio (PNG, JPG o SVG · máx. 2 MB)"
          htmlFor="st-logo"
          hint={logoStatus}
        >
          <TechnicalInput
            id="st-logo"
            type="file"
            accept="image/png,image/jpeg,image/svg+xml"
            onChange={(e) => void handleLogoFileChange(e)}
          />
        </FormField>

        <FormField label="Condiciones de pago estándar" htmlFor="st-payment">
          <TechnicalTextarea
            id="st-payment"
            value={defaultPaymentTerms}
            onChange={(e) => setDefaultPaymentTerms(e.target.value)}
          />
        </FormField>

        <FormField label="Exclusiones estándar" htmlFor="st-exclusions">
          <TechnicalTextarea
            id="st-exclusions"
            value={defaultExclusions}
            onChange={(e) => setDefaultExclusions(e.target.value)}
          />
        </FormField>

        <FormField label="Pie de página comercial por defecto" htmlFor="st-footer">
          <TechnicalTextarea
            id="st-footer"
            value={defaultFooterText}
            onChange={(e) => setDefaultFooterText(e.target.value)}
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
