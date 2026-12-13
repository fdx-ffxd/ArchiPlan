import { ApiError, performSilentRefresh } from './apiClient';
import { loadStoredSession } from './sessionStorage';

function extractFileNameFromHeader(header: string | null, fallback: string): string {
  if (!header) {
    return fallback;
  }
  const utf8Match = /filename\*=UTF-8''([^;\n]+)/i.exec(header);
  if (utf8Match?.[1]) {
    return decodeURIComponent(utf8Match[1].trim());
  }
  const basicMatch = /filename="?([^";\n]+)"?/i.exec(header);
  if (basicMatch?.[1]) {
    return basicMatch[1].trim();
  }
  return fallback;
}

function triggerBrowserDownload(blob: Blob, fileName: string): void {
  const objectUrl = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = objectUrl;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
}

async function downloadAuthenticatedFile(url: string, fallbackFileName: string): Promise<string> {
  let session = loadStoredSession();

  const execute = (token?: string) => {
    const headers = new Headers();
    if (token) {
      headers.set('Authorization', `Bearer ${token}`);
    }
    return fetch(url, { method: 'GET', headers });
  };

  let response = await execute(session?.accessToken);

  if (response.status === 401 && session?.refreshToken) {
    const refreshed = await performSilentRefresh();
    if (refreshed) {
      session = refreshed;
      response = await execute(session.accessToken);
    }
  }

  if (!response.ok) {
    let message = `Error HTTP ${response.status} al generar el entregable.`;
    try {
      const body = (await response.json()) as {
        error?: string;
        title?: string;
        detail?: string;
      };
      if (body.error) {
        message = body.error;
      } else if (body.detail) {
        message = body.detail;
      } else if (body.title) {
        message = body.title;
      }
    } catch {
      // Ignore non-JSON error responses
    }
    throw new ApiError(response.status, message);
  }

  const blob = await response.blob();
  const fileName = extractFileNameFromHeader(
    response.headers.get('content-disposition'),
    fallbackFileName,
  );
  triggerBrowserDownload(blob, fileName);
  return fileName;
}

export function downloadClientBudgetPdf(projectId: string, versionId: string): Promise<string> {
  return downloadAuthenticatedFile(
    `/api/projects/${projectId}/versions/${versionId}/export/pdf-client`,
    'ArchiPlan_Presupuesto_Cliente.pdf',
  );
}

export function downloadProfessionalBudgetPdf(
  projectId: string,
  versionId: string,
): Promise<string> {
  return downloadAuthenticatedFile(
    `/api/projects/${projectId}/versions/${versionId}/export/pdf-professional`,
    'ArchiPlan_Presupuesto_Profesional.pdf',
  );
}

interface ExcelExportOptions {
  indexType?: 'NONE' | 'IPC' | 'ICC';
  basePeriod?: string | null;
}

export function downloadProfessionalExcel(
  projectId: string,
  versionId: string,
  options?: ExcelExportOptions,
): Promise<string> {
  const params = new URLSearchParams();
  if (options?.indexType && options.indexType !== 'NONE') {
    params.set('indexType', options.indexType);
  }
  if (options?.basePeriod) {
    params.set('basePeriod', options.basePeriod);
  }
  const qs = params.toString();
  const suffix = qs ? `?${qs}` : '';

  return downloadAuthenticatedFile(
    `/api/projects/${projectId}/versions/${versionId}/export/excel${suffix}`,
    'ArchiPlan_Presupuesto_Profesional.xlsx',
  );
}

export function downloadTriplicateCertificatePdf(
  projectId: string,
  certificateId: string,
): Promise<string> {
  return downloadAuthenticatedFile(
    `/api/projects/${projectId}/certificates/${certificateId}/export/pdf-triplicate`,
    'ArchiPlan_Certificado_Triplicado.pdf',
  );
}
