export type CatalogResourceType = 'Material' | 'Labor' | 'Equipment' | 'Subcontract';

export type LaborTradeCode =
  | 'ALBANILERIA'
  | 'HORMIGON_ARMADO'
  | 'MOVIMIENTO_SUELOS'
  | 'STEEL_FRAMING'
  | 'ESTRUCTURA_METALICA'
  | 'CARPINTERIA_MADERA'
  | 'OBRA_SECA'
  | 'CUBIERTAS_ZINGUERIA'
  | 'REVOQUES_YESERIA'
  | 'PISOS_REVESTIMIENTOS'
  | 'CARPINTERIA_ABERTURAS'
  | 'VIDRIERIA'
  | 'PINTURA'
  | 'ELECTRICIDAD'
  | 'SANITARIA'
  | 'GAS_MATRICULADO'
  | 'CLIMATIZACION'
  | 'PAISAJISMO_JARDINERIA'
  | 'RIEGO_AUTOMATIZADO'
  | 'MOBILIARIO_EQUIPAMIENTO'
  | 'MARMOLERIA'
  | 'LIMPIEZA_VARIOS';

export const CANONICAL_UNITS = ['m2', 'm3', 'm', 'kg', 'u', 'gl', 'hs', 'jnal'] as const;

export const LABOR_TRADES: readonly { code: LaborTradeCode; label: string }[] = [
  { code: 'ALBANILERIA', label: 'Albañilería' },
  { code: 'HORMIGON_ARMADO', label: 'Hormigón Armado' },
  { code: 'MOVIMIENTO_SUELOS', label: 'Movimiento de Suelos' },
  { code: 'STEEL_FRAMING', label: 'Steel Framing' },
  { code: 'ESTRUCTURA_METALICA', label: 'Estructura Metálica' },
  { code: 'CARPINTERIA_MADERA', label: 'Carpintería de Madera' },
  { code: 'OBRA_SECA', label: 'Obra Seca' },
  { code: 'CUBIERTAS_ZINGUERIA', label: 'Cubiertas y Zinguería' },
  { code: 'REVOQUES_YESERIA', label: 'Revoques y Yesería' },
  { code: 'PISOS_REVESTIMIENTOS', label: 'Pisos y Revestimientos' },
  { code: 'CARPINTERIA_ABERTURAS', label: 'Carpintería y Aberturas' },
  { code: 'VIDRIERIA', label: 'Vidriería' },
  { code: 'PINTURA', label: 'Pintura' },
  { code: 'ELECTRICIDAD', label: 'Electricidad' },
  { code: 'SANITARIA', label: 'Sanitaria' },
  { code: 'GAS_MATRICULADO', label: 'Gas Matriculado' },
  { code: 'CLIMATIZACION', label: 'Climatización' },
  { code: 'PAISAJISMO_JARDINERIA', label: 'Paisajismo y Jardinería' },
  { code: 'RIEGO_AUTOMATIZADO', label: 'Riego Automatizado' },
  { code: 'MOBILIARIO_EQUIPAMIENTO', label: 'Mobiliario y Equipamiento' },
  { code: 'MARMOLERIA', label: 'Marmolería' },
  { code: 'LIMPIEZA_VARIOS', label: 'Limpieza y Varios' },
] as const;

const LABOR_TRADE_MAP = new Map<string, string>(
  LABOR_TRADES.map((entry) => [entry.code, entry.label]),
);

export function getLaborTradeLabel(code?: string | null): string {
  if (!code) {
    return 'Albañilería';
  }
  return LABOR_TRADE_MAP.get(code.toUpperCase()) ?? code;
}

export interface CatalogTemplateSummary {
  id: string;
  tenantId: string | null;
  scope: 'global' | 'tenant';
  typology: string;
  code: string;
  name: string;
  description: string;
  isSystemPreset: boolean;
  chapterCount: number;
  itemCount: number;
}

export interface CatalogResource {
  id: string;
  tenantId: string | null;
  scope: 'global' | 'tenant';
  code: string;
  type: CatalogResourceType;
  name: string;
  unit: string;
  currencyCode: string;
  unitPrice: number;
  effectiveDate: string;
  updatedAtUtc: string;
}

export interface CatalogItemResource {
  id: string;
  catalogResourceId: string;
  resourceCode: string;
  resourceType: CatalogResourceType;
  resourceName: string;
  resourceUnit: string;
  currencyCode: string;
  unitPrice: number;
  yield: number;
  wastePercentage: number;
  directCost: number;
}

export interface CatalogItem {
  id: string;
  subChapterId: string;
  tenantId: string | null;
  code: string;
  name: string;
  unit: string;
  technicalDescription: string;
  sortOrder: number;
  resources: CatalogItemResource[];
  sourceReferenceCode?: string | null;
  laborTrade?: LaborTradeCode | string;
  crewComposition?: string;
  standardLaborHoursPerUnit?: number;
  laborConditioningFactor?: number;
  effectiveLaborHoursPerUnit?: number;
  laborConditioningNotes?: string;
  requiredEquipmentNotes?: string;
}

export interface CatalogSubChapter {
  id: string;
  chapterId: string;
  tenantId: string | null;
  code: string;
  name: string;
  description: string | null;
  sortOrder: number;
  items: CatalogItem[];
}

export interface CatalogChapter {
  id: string;
  templateId: string;
  tenantId: string | null;
  code: string;
  name: string;
  description: string | null;
  sortOrder: number;
  subChapters: CatalogSubChapter[];
}

export interface CatalogTemplateTree {
  id: string;
  tenantId: string | null;
  scope: 'global' | 'tenant';
  typology: string;
  code: string;
  name: string;
  description: string;
  isSystemPreset: boolean;
  chapters: CatalogChapter[];
}

export interface CatalogImportDiffEntry {
  entityType: string;
  code: string;
  action: 'CREATE' | 'UPDATE' | 'UNCHANGED';
  fieldSummary: string;
  oldUnitPrice: number | null;
  newUnitPrice: number | null;
}

export interface CatalogImportResult {
  schemaVersion: string;
  applied: boolean;
  createdCount: number;
  updatedCount: number;
  unchangedCount: number;
  changes: CatalogImportDiffEntry[];
}
