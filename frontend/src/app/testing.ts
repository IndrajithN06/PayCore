// Data shared by the specs. Not used by the application.
import { PaymentDetail, PaymentSummary } from './core/payments/payment.models';

export const ID = '01a2b8f1-e222-7902-8c4b-0d0c88fbb1cf';

export function summary(changes: Partial<PaymentSummary> = {}): PaymentSummary {
  return {
    id: ID,
    orderId: '36d59905-f3f2-4897-875b-8c6321aa1ff0',
    amount: 200000,
    currency: 'INR',
    status: 'Captured',
    releaseStatus: 'Pending',
    pendingCaptureAmount: 0,
    captureNeedsReconciliation: false,
    createdAt: '2026-12-28T10:00:00Z',
    ...changes,
  };
}

export function detail(changes: Partial<PaymentDetail> = {}): PaymentDetail {
  return {
    ...summary(),
    amountAuthorized: 200000,
    amountCaptured: 120000,
    amountReleased: 0,
    outstandingAuthorization: 80000,
    failureReason: null,
    releaseFailureReason: null,
    captureAttempts: [
      {
        amount: 120000,
        status: 'Succeeded',
        startedAt: '2026-12-28T10:01:00Z',
        resolvedAt: '2026-12-28T10:02:00Z',
      },
    ],
    releaseAttempts: [{ status: 'Pending', startedAt: '2026-12-28T10:02:00Z', resolvedAt: null }],
    ...changes,
  };
}
