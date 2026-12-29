import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { BehaviorSubject, forkJoin, map, switchMap } from 'rxjs';
import { LoadState, keepWhileLoading, toLoadState } from '../../core/load-state';
import { DashboardApi } from '../../core/payments/dashboard-api';
import {
  DashboardSummary,
  PAYMENT_STATUSES,
  PaymentList,
} from '../../core/payments/payment.models';
import { PaymentsApi } from '../../core/payments/payments-api';
import { Icon } from '../../shared/icon';
import { MoneyPipe } from '../../shared/money';
import { ShortIdPipe } from '../../shared/short-id';
import { EmptyState, ErrorPanel, Loading } from '../../shared/state-views';
import { StatusBadge, statusLabel } from '../../shared/status-badge';

interface Overview {
  summary: DashboardSummary;
  recent: PaymentList;
  totalPayments: number;
  distribution: { status: string; label: string; count: number; percent: number }[];
  loadedAt: Date;
}

@Component({
  selector: 'app-dashboard',
  imports: [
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
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
})
export class Dashboard {
  private readonly dashboardApi = inject(DashboardApi);
  private readonly paymentsApi = inject(PaymentsApi);
  private readonly reload$ = new BehaviorSubject<void>(undefined);

  protected readonly state = toSignal(
    this.reload$.pipe(
      switchMap(() => toLoadState(this.load())),
      keepWhileLoading(),
    ),
    { initialValue: { kind: 'loading' } as LoadState<Overview> },
  );

  protected reload(): void {
    this.reload$.next();
  }

  private load() {
    return forkJoin({
      summary: this.dashboardApi.summary(),
      recent: this.paymentsApi.list({ status: null, page: 1, pageSize: 5 }),
    }).pipe(map(({ summary, recent }) => toOverview(summary, recent)));
  }
}

function toOverview(summary: DashboardSummary, recent: PaymentList): Overview {
  const totalPayments = PAYMENT_STATUSES.reduce((sum, s) => sum + summary.countsByStatus[s], 0);

  return {
    summary,
    recent,
    totalPayments,
    distribution: PAYMENT_STATUSES.map((status) => {
      const count = summary.countsByStatus[status];
      const percent = totalPayments === 0 ? 0 : Math.round((count / totalPayments) * 100);
      return { status, label: statusLabel(status), count, percent };
    }),
    loadedAt: new Date(),
  };
}
