export type BudgetVersionType = 'BASE' | 'ADICIONAL';
export type BudgetVersionStatus = 'BORRADOR' | 'EMITIDO' | 'CONGELADO';

export interface StudioProfile {
  id: string;
  tenantId: string;
  studioName: string;
  professionalLicense: string | null;
  address: string | null;
  phone: string | null;
  email: string | null;
  hasLogo: boolean;
  logoFileName: string | null;
  logoContentType: string | null;
  defaultPaymentTerms: string | null;
  defaultExclusions: string | null;
  defaultFooterText: string | null;
  updatedAtUtc: string;
}

export interface ProjectSummary {
  id: string;
  code: string;
  name: string;
  location: string;
  coveredAreaM2: number;
  semiCoveredAreaM2: number;
  clientName: string;
  activeVersionId: string;
  activeVersionCode: string;
  activeVersionType: BudgetVersionType;
  activeVersionStatus: BudgetVersionStatus;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  directTotal: number;
  versionCount: number;
  createdAtUtc: string;
}

export interface BudgetVersionSummary {
  id: string;
  versionNumber: number;
  versionCode: string;
  type: BudgetVersionType;
  status: BudgetVersionStatus;
  baseVersionId: string | null;
  issuedAtUtc: string | null;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  frozenHashSha256: string | null;
  directTotal: number;
  createdAtUtc: string;
}

interface ProjectItemResource {
  id: string;
  sourceCatalogResourceId: string | null;
  resourceCode: string;
  resourceType: string;
  resourceName: string;
  unit: string;
  currencyCode: string;
  unitPrice: number;
  yield: number;
  wastePercentage: number;
  directCost: number;
}

interface ProjectItem {
  id: string;
  projectSubChapterId: string;
  sourceCatalogItemId: string | null;
  code: string;
  name: string;
  unit: string;
  quantity: number;
  technicalDescription: string;
  sortOrder: number;
  directUnitCost: number;
  directSubtotal: number;
  resources: ProjectItemResource[];
}

interface ProjectSubChapter {
  id: string;
  projectChapterId: string;
  code: string;
  name: string;
  description: string | null;
  sortOrder: number;
  items: ProjectItem[];
}

export interface ProjectChapter {
  id: string;
  budgetVersionId: string;
  code: string;
  name: string;
  description: string | null;
  sortOrder: number;
  directSubtotal: number;
  subChapters: ProjectSubChapter[];
}

export interface BudgetVersionDetail extends BudgetVersionSummary {
  projectId: string;
  chapters: ProjectChapter[];
}

export interface ProjectDetail {
  id: string;
  code: string;
  name: string;
  location: string;
  coveredAreaM2: number;
  semiCoveredAreaM2: number;
  clientName: string;
  clientTaxId: string | null;
  clientAddress: string | null;
  clientContact: string | null;
  executionTermDays: number;
  offerValidityDays: number;
  paymentTerms: string;
  exclusions: string;
  technicalNotes: string;
  createdAtUtc: string;
  versions: BudgetVersionSummary[];
  selectedVersion: BudgetVersionDetail;
}

export interface CatalogPriceSyncChange {
  itemCode: string;
  resourceCode: string;
  resourceName: string;
  oldCurrencyCode: string;
  newCurrencyCode: string;
  oldUnitPrice: number;
  newUnitPrice: number;
}

export interface CatalogPriceSyncResult {
  applied: boolean;
  updatedCount: number;
  unchangedCount: number;
  changes: CatalogPriceSyncChange[];
}
