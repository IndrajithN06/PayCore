import { CaptureAttempt, PaymentDetail, ReleaseAttempt } from '../../core/payments/payment.models';
import { formatMoney } from '../../shared/money';
import { IconName } from '../../shared/icon';

export type Tone = 'neutral' | 'success' | 'warning' | 'danger';

export interface Outcome {
  label: string;
  tone: Tone;
}

export interface ActivityEvent {
  at: string;
  title: string;
  detail: string;
  tone: Tone;
  icon: IconName;
}

/**
 * Whether a capture report is money. A provider's "success" is only counted
 * when the payment's confirmed captured amount reflects it.
 */
export function captureOutcome(payment: PaymentDetail, attempt: CaptureAttempt): Outcome {
  if (attempt.status === 'Pending') {
    return { label: 'Awaiting result', tone: 'warning' };
  }
  if (attempt.status === 'Rejected') {
    return { label: 'Refused by provider', tone: 'neutral' };
  }
  if (payment.captureNeedsReconciliation) {
    return { label: 'Under review', tone: 'danger' };
  }
  return payment.amountCaptured === attempt.amount
    ? { label: 'Counted as captured', tone: 'success' }
    : { label: 'Provider report only', tone: 'warning' };
}

export function releaseOutcome(attempt: ReleaseAttempt): Outcome {
  switch (attempt.status) {
    case 'Pending':
      return { label: 'Awaiting confirmation', tone: 'warning' };
    case 'Rejected':
      return { label: 'Refused by provider', tone: 'neutral' };
    default:
      return { label: 'Confirmed', tone: 'success' };
  }
}

/** Oldest first, built only from the times the API returns. */
export function toActivity(payment: PaymentDetail): ActivityEvent[] {
  const money = (amount: number) => formatMoney(amount, payment.currency);
  const events: ActivityEvent[] = [
    {
      at: payment.createdAt,
      title: 'Payment created',
      detail: `${money(payment.amount)} requested`,
      tone: 'neutral',
      icon: 'plus',
    },
  ];

  for (const attempt of payment.captureAttempts) {
    const outcome = captureOutcome(payment, attempt);

    if (attempt.startedAt) {
      const pending = attempt.status === 'Pending';
      events.push({
        at: attempt.startedAt,
        title: 'Capture requested',
        detail: pending
          ? `${money(attempt.amount)} · no result yet`
          : `${money(attempt.amount)} sent to the provider`,
        tone: pending ? 'warning' : 'neutral',
        icon: pending ? 'clock' : 'forward',
      });
    }
    if (attempt.resolvedAt) {
      const succeeded = attempt.status === 'Succeeded';
      events.push({
        at: attempt.resolvedAt,
        title: succeeded ? 'Provider reported capture success' : 'Provider refused the capture',
        detail: `${money(attempt.amount)} · ${outcome.label.toLowerCase()}`,
        tone: outcome.tone,
        icon: outcome.tone === 'success' ? 'check' : succeeded ? 'alert' : 'cross',
      });
    }
  }

  for (const attempt of payment.releaseAttempts) {
    const pending = attempt.status === 'Pending';
    events.push({
      at: attempt.startedAt,
      title: 'Release of unused authorization requested',
      detail: pending ? 'Not yet confirmed by the provider' : 'Sent to the provider',
      tone: pending ? 'warning' : 'neutral',
      icon: pending ? 'clock' : 'forward',
    });
    if (attempt.resolvedAt) {
      const succeeded = attempt.status === 'Succeeded';
      events.push({
        at: attempt.resolvedAt,
        title: succeeded ? 'Provider confirmed the release' : 'Provider refused the release',
        detail: succeeded ? 'The unused hold is released' : 'The hold is still outstanding',
        tone: succeeded ? 'success' : 'danger',
        icon: succeeded ? 'check' : 'cross',
      });
    }
  }

  // Sorting is stable, so events with the same time keep the order above.
  return events.sort((a, b) => Date.parse(a.at) - Date.parse(b.at));
}
