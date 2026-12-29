import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, combineLatest, map, shareReplay, switchMap } from 'rxjs';
import { MembershipService } from '../../core/auth/membership.service';
import { LoadState, keepWhileLoading, toLoadState } from '../../core/load-state';
import {
  PAYMENT_STATUSES,
  PaymentList,
  PaymentListQuery,
  PaymentStatus,
} from '../../core/payments/payment.models';
import { PaymentsApi } from '../../core/payments/payments-api';
import { Icon } from '../../shared/icon';
import { MoneyPipe } from '../../shared/money';
import { ShortIdPipe } from '../../shared/short-id';
import { EmptyState, ErrorPanel, Loading } from '../../shared/state-views';
import { StatusBadge, statusLabel } from '../../shared/status-badge';

import { NewPayment } from './new-payment';

const PAGE_SIZES = [10, 20, 50, 100];
const DEFAULT_PAGE_SIZE = 10;

/** Reads the filter and page from the URL. Anything invalid falls back to the default. */
export function toQuery(params: ParamMap): PaymentListQuery {
  const status = PAYMENT_STATUSES.find((s) => s === params.get('status')) ?? null;
  const page = Number(params.get('page'));
  const pageSize = Number(params.get('pageSize'));

  return {
    status,
    page: Number.isInteger(page) && page >= 1 && page <= 2_147_483_647 ? page : 1,
    pageSize: PAGE_SIZES.includes(pageSize) ? pageSize : DEFAULT_PAGE_SIZE,
  };
}

@Component({
  selector: 'app-payments-list',
  imports: [
    NewPayment,
    Icon,
    DatePipe,
    RouterLink,
    MoneyPipe,
    ShortIdPipe,
    StatusBadge,
    Loading,
    EmptyState,
    ErrorPanel,
  ],
  templateUrl: './payments-list.html',
  styleUrl: './payments-list.scss',
})
export class PaymentsList {
  private readonly api = inject(PaymentsApi);
  protected readonly membership = inject(MembershipService);
  protected readonly creating = signal(false);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly reload$ = new BehaviorSubject<void>(undefined);

  protected readonly statuses = PAYMENT_STATUSES;
  protected readonly pageSizes = PAGE_SIZES;
  protected readonly label = statusLabel;

  // The URL holds the filter and page, so refresh and the back button keep them.
  private readonly query$ = this.route.queryParamMap.pipe(
    map(toQuery),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected readonly query = toSignal(this.query$, {
    initialValue: toQuery(this.route.snapshot.queryParamMap),
  });

  protected readonly state = toSignal(
    combineLatest([this.query$, this.reload$]).pipe(
      // switchMap drops a slow earlier request when the filter changes.
      switchMap(([query]) => toLoadState(this.api.list(query))),
      keepWhileLoading(),
    ),
    { initialValue: { kind: 'loading' } as LoadState<PaymentList> },
  );

  protected lastPage(list: PaymentList): number {
    return Math.max(1, Math.ceil(list.total / list.pageSize));
  }

  protected filterBy(value: string): void {
    this.navigate({ status: (value || null) as PaymentStatus | null, page: 1 });
  }

  protected resize(value: string): void {
    this.navigate({ pageSize: Number(value), page: 1 });
  }

  protected goTo(page: number): void {
    this.navigate({ page });
  }

  protected reload(): void {
    this.reload$.next();
  }

  private navigate(change: Partial<PaymentListQuery>): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { ...this.query(), ...change },
    });
  }
}
