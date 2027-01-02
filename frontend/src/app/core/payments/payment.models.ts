// These mirror the API's response records. Money is a whole number of paise.

export const PAYMENT_STATUSES = [
  'Created',
  'Authorized',
  'Captured',
  'PartiallyRefunded',
  'Refunded',
  'Voided',
  'Failed',
] as const;

export type PaymentStatus = (typeof PAYMENT_STATUSES)[number];
export type ReleaseStatus = 'None' | 'Pending' | 'Released' | 'Failed';
export type AttemptStatus = 'Pending' | 'Rejected' | 'Succeeded';

export interface PaymentSummary {
  id: string;
  orderId: string;
  amount: number;
  currency: string;
  status: PaymentStatus;
  releaseStatus: ReleaseStatus;
  pendingCaptureAmount: number;
  captureNeedsReconciliation: boolean;
  createdAt: string;
}

export interface PaymentList {
  items: PaymentSummary[];
  page: number;
  pageSize: number;
  total: number;
}

export interface CaptureAttempt {
  amount: number;
  status: AttemptStatus;
  startedAt: string | null;
  resolvedAt: string | null;
}

export interface ReleaseAttempt {
  status: AttemptStatus;
  startedAt: string;
  resolvedAt: string | null;
}

export interface PaymentDetail extends PaymentSummary {
  amountAuthorized: number;
  amountCaptured: number;
  amountReleased: number;
  outstandingAuthorization: number;
  failureReason: string | null;
  releaseFailureReason: string | null;
  captureAttempts: CaptureAttempt[];
  releaseAttempts: ReleaseAttempt[];
}

export interface LedgerEntry {
  account: 'ProviderClearing' | 'MerchantPayable';
  direction: 'Debit' | 'Credit';
  amount: number;
}

export interface LedgerTransaction {
  id: string;
  kind: 'Capture';
  amount: number;
  currency: string;
  createdAt: string;
  entries: LedgerEntry[];
}

export interface CurrencyTotal {
  currency: string;
  grossCaptured: number;
}

export interface DashboardSummary {
  countsByStatus: Record<PaymentStatus, number>;
  needingReconciliation: number;
  totals: CurrencyTotal[];
}

export interface PaymentListQuery {
  status: PaymentStatus | null;
  page: number;
  pageSize: number;
}

export interface CreatePaymentRequest {
  orderId: string;
  amount: number;
  currency: 'INR';
}
