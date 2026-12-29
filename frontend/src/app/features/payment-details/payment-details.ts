import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { BehaviorSubject, combineLatest, map, of, switchMap } from 'rxjs';
import { LoadState, toLoadState } from '../../core/load-state';
import { PaymentDetail } from '../../core/payments/payment.models';
import { PaymentsApi } from '../../core/payments/payments-api';
import { CopyButton } from '../../shared/copy-button';
import { Icon } from '../../shared/icon';
import { MoneyPipe } from '../../shared/money';
import { ErrorPanel, EmptyState, Loading } from '../../shared/state-views';
import { StatusBadge, statusLabel } from '../../shared/status-badge';
import { captureOutcome, releaseOutcome, toActivity } from './activity';

const ID_SHAPE = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

@Component({
  selector: 'app-payment-details',
  imports: [
    DatePipe,
    RouterLink,
    MoneyPipe,
    StatusBadge,
    Loading,
    EmptyState,
    ErrorPanel,
    Icon,
    CopyButton,
  ],
  templateUrl: './payment-details.html',
  styleUrl: './payment-details.scss',
})
export class PaymentDetails {
  private readonly api = inject(PaymentsApi);
  private readonly route = inject(ActivatedRoute);
  private readonly reload$ = new BehaviorSubject<void>(undefined);

  protected readonly state = toSignal(
    combineLatest([this.route.paramMap.pipe(map((p) => p.get('id') ?? '')), this.reload$]).pipe(
      switchMap(([id]) =>
        // Something that is not an id cannot be a payment, so it is never requested.
        ID_SHAPE.test(id)
          ? toLoadState(this.api.get(id))
          : of<LoadState<PaymentDetail>>({ kind: 'not-found' }),
      ),
    ),
    { initialValue: { kind: 'loading' } as LoadState<PaymentDetail> },
  );

  protected readonly captureOutcome = captureOutcome;
  protected readonly releaseOutcome = releaseOutcome;
  protected readonly toActivity = toActivity;
  protected readonly label = statusLabel;

  /** A share of the authorization, for drawing the bar. */
  protected share(part: number, authorized: number): number {
    return authorized === 0 ? 0 : (part / authorized) * 100;
  }

  protected reload(): void {
    this.reload$.next();
  }
}
