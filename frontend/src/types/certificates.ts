export type WorkCertificateStatus = 'BORRADOR' | 'EMITIDO' | 'ANULADO';

export interface CertifiableItemAvailability {
  projectItemId: string;
  itemCode: string;
  itemName: string;
  unit: string;
  sourceVersionCode: string;
  contractQuantity: number;
  unitPriceSnapshot: number;
  previousCertifiedQuantity: number;
  remainingQuantity: number;
}

interface WorkCertificateLine {
  id: string;
  projectItemId: string;
  itemCode: string;
  itemName: string;
  unit: string;
  sourceVersionCode: string;
  contractQuantity: number;
  unitPriceSnapshot: number;
  previousCertifiedQuantity: number;
  currentPeriodQuantity: number;
  accumulatedQuantity: number;
  previousPercentage: number;
  currentPercentage: number;
  accumulatedPercentage: number;
  currentPeriodAmount: number;
  accumulatedAmount: number;
}

export interface WorkCertificate {
  id: string;
  projectId: string;
  budgetVersionId: string;
  sequenceNumber: number;
  certificateNumber: string;
  periodStart: string;
  periodEnd: string;
  issueDate: string;
  status: WorkCertificateStatus;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  appliedExchangeRateValue: number;
  appliedExchangeRateDate: string;
  appliedExchangeRateType: string;
  indexType: string | null;
  baseIndexPeriodCode: string | null;
  certIndexPeriodCode: string | null;
  indexAdjustmentFactor: number;
  retentionFundPercent: number;
  advanceDeductionPercent: number;
  applyProportionalIndirects: boolean;
  applyProportionalFees: boolean;
  notes: string | null;
  directCurrentPeriodAmount: number;
  directAccumulatedAmount: number;
  proportionalIndirectsAmount: number;
  proportionalFeesAmount: number;
  subtotalBeforeAdjustment: number;
  indexAdjustmentAmount: number;
  grossCurrentPeriodAmount: number;
  retentionFundAmount: number;
  advanceDeductionAmount: number;
  netPayablePrimary: number;
  netPayableSecondary: number;
  overallPreviousPercent: number;
  overallCurrentPercent: number;
  overallAccumulatedPercent: number;
  frozenHashSha256: string | null;
  issuedAtUtc: string | null;
  voidedAtUtc: string | null;
  voidReason: string | null;
  createdAtUtc: string;
  lines: WorkCertificateLine[];
}

interface SignatureBlock {
  roleTitle: string;
  counterpartyName: string;
  clarificationLine: string;
}

interface TriplicateCopy {
  copyNumber: number;
  copyLabel: 'ORIGINAL' | 'DUPLICADO' | 'TRIPLICADO';
  recipientLabel: string;
  signatureBlocks: SignatureBlock[];
}

export interface CertificateTriplicatePayload {
  studioName: string;
  studioRegistration: string | null;
  studioAddress: string | null;
  projectCode: string;
  projectName: string;
  projectLocation: string;
  clientName: string;
  clientTaxId: string | null;
  certificate: WorkCertificate;
  copies: TriplicateCopy[];
}
