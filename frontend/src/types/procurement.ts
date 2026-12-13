import type { CalculatedBudgetTree } from './budget';
import type { CatalogResourceType } from './catalog';
import type { BudgetVersionStatus } from './projects';

interface ExplodedResourceParticipation {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemUnit: string;
  itemTakeoffQuantity: number;
  consumptionPerUnit: number;
  theoreticalWastePercent: number;
  netQuantity: number;
  wasteQuantity: number;
  grossQuantity: number;
  nativeCurrencyCode: string;
  nativeUnitPrice: number;
  unitPriceInBaseCurrency: number;
  costBase: number;
  costSecondary: number;
}

export interface ExplodedResource {
  resourceCode: string;
  resourceType: CatalogResourceType;
  resourceName: string;
  unit: string;
  netQuantity: number;
  wasteQuantity: number;
  grossQuantity: number;
  weightedUnitPriceBase: number;
  totalCostBase: number;
  totalCostSecondary: number;
  incidencePercent: number;
  cumulativeIncidencePercent: number;
  abcClass: 'A' | 'B' | 'C';
  participations: ExplodedResourceParticipation[];
}

export interface ResourceExplosion {
  budgetVersionId: string;
  projectId: string;
  versionCode: string;
  status: BudgetVersionStatus;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  appliedExchangeRateValue: number;
  appliedExchangeRateDate: string;
  appliedExchangeRateType: string;
  materialsTotalBase: number;
  materialsTotalSecondary: number;
  laborTotalBase: number;
  laborTotalSecondary: number;
  laborTotalQuantity: number;
  equipmentTotalBase: number;
  equipmentTotalSecondary: number;
  subcontractTotalBase: number;
  subcontractTotalSecondary: number;
  projectDirectTotalBase: number;
  projectDirectTotalSecondary: number;
  explodedTotalBase: number;
  explodedTotalSecondary: number;
  resources: ExplodedResource[];
}

export interface SupplierQuote {
  id: string;
  supplierId: string;
  supplierName: string;
  resourceCode: string;
  resourceName: string;
  unit: string;
  currencyCode: string;
  unitPrice: number;
  quoteDate: string;
  validUntilDate: string | null;
  paymentTerms: string | null;
  notes: string | null;
  createdAtUtc: string;
}

export interface Supplier {
  id: string;
  legalName: string;
  taxId: string | null;
  specialty: string;
  contactName: string | null;
  email: string | null;
  phone: string | null;
  notes: string | null;
  createdAtUtc: string;
  quotes: SupplierQuote[];
}

export interface ResourceQuoteComparison {
  resourceCode: string;
  resourceName: string;
  unit: string;
  bestQuoteId: string;
  bestSupplierName: string;
  bestCurrencyCode: string;
  bestUnitPrice: number;
  quotes: SupplierQuote[];
}

export interface ApplySupplierQuoteResult {
  supplierQuoteId: string;
  supplierName: string;
  resourceCode: string;
  currencyCode: string;
  appliedUnitPrice: number;
  updatedApuLinesCount: number;
  previousDirectTotal: number;
  newDirectTotal: number;
  updatedTree: CalculatedBudgetTree;
}
