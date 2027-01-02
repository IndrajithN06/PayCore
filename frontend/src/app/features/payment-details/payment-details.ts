import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  BehaviorSubject,
  Observable,
  catchError,
  combineLatest,
  map,
  of,
  startWith,
  switchMap,
} from 'rxjs';
import { MembershipService } from '../../core/auth/membership.service';
import { LoadState, toLoadState } from '../../core/load-state';
import { LedgerTransaction, PaymentDetail } from '../../core/payments/payment.models';
import { PaymentsApi } from '../../core/payments/payments-api';
import { CopyButton } from '../../shared/copy-button';
import { Icon } from '../../shared/icon';
import { MoneyPipe } from '../../shared/money';
import { toPaise } from '../payments-list/rupees';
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
  protected readonly membership = inject(MembershipService);
  protected readonly busy = signal(false);
  protected readonly commandError = signal('');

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

  /** Read again after every command, like the payment itself. Null means it could not be read. */
  protected readonly ledger = toSignal(
    combineLatest([this.route.paramMap.pipe(map((p) => p.get('id') ?? '')), this.reload$]).pipe(
      switchMap(([id]) =>
        ID_SHAPE.test(id)
          ? this.api.ledger(id).pipe(
              catchError(() => of(null)),
              startWith([] as LedgerTransaction[]),
            )
          : of([] as LedgerTransaction[]),
      ),
    ),
    { initialValue: [] as LedgerTransaction[] },
  );

  protected readonly captureOutcome = captureOutcome;
  protected readonly releaseOutcome = releaseOutcome;
  protected readonly toActivity = toActivity;
  protected readonly label = statusLabel;

  /** A share of the authorization, for drawing the bar. */
  protected share(part: number, authorized: number): number {
    return authorized === 0 ? 0 : (part / authorized) * 100;
  }

  protected authorize(id: string, cardToken: 'tok_approve' | 'tok_decline'): void {
    this.run(() => this.api.authorize(id, cardToken));
  }

  /** An empty box means the whole hold. */
  protected capture(payment: PaymentDetail, rupees: string): void {
    const amount = rupees.trim() === '' ? payment.amountAuthorized : toPaise(rupees);
    if (amount === null || amount > payment.amountAuthorized) {
      this.commandError.set('Enter an amount above zero, no more than the authorized amount.');
      return;
    }
    this.run(() => this.api.capture(payment.id, amount));
  }

  protected voidPayment(id: string): void {
    this.run(() => this.api.void(id));
  }

  /** Whatever happens, the payment is read again: the server says what is true. */
  private run(command: () => Observable<PaymentDetail>): void {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.commandError.set('');

    command().subscribe({
      next: () => {
        this.busy.set(false);
        this.reload();
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        this.commandError.set(
          error.status === 409
            ? 'This payment changed or no longer allows that. Its current state is shown.'
            : error.status === 403
              ? 'Your role cannot do that.'
              : 'No answer received. Check the state shown before trying again.',
        );
        this.reload();
      },
    });
  }

  protected reload(): void {
    this.reload$.next();
  }
}
