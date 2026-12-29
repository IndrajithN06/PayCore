import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { DashboardApi } from '../../core/payments/dashboard-api';
import { DashboardSummary, PaymentList } from '../../core/payments/payment.models';
import { PaymentsApi } from '../../core/payments/payments-api';
import { summary } from '../../testing';
import { Dashboard } from './dashboard';

const totals: DashboardSummary = {
  countsByStatus: {
    Created: 1,
    Authorized: 2,
    Captured: 3,
    PartiallyRefunded: 0,
    Refunded: 0,
    Voided: 0,
    Failed: 0,
  },
  needingReconciliation: 1,
  totals: [{ currency: 'INR', grossCaptured: 520000 }],
};

const recent: PaymentList = { items: [summary()], page: 1, pageSize: 5, total: 6 };

async function render(summaryCall: () => unknown, list: PaymentList = recent) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      { provide: DashboardApi, useValue: { summary: summaryCall } },
      { provide: PaymentsApi, useValue: { list: () => of(list) } },
    ],
  });
  const fixture = TestBed.createComponent(Dashboard);
  await fixture.whenStable();

  const element = fixture.nativeElement as HTMLElement;
  const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.trim();
  return { fixture, element, text };
}

describe('Dashboard', () => {
  it('shows loading until the data arrives', async () => {
    const { element } = await render(() => new Subject());

    expect(element.textContent).toContain('Loading overview');
  });

  it('shows counts, gross captured and recent payments', async () => {
    const { element, text } = await render(() => of(totals));

    expect(text('total')).toBe('6');
    expect(text('captured')).toBe('3');
    expect(text('reconciliation')).toBe('1');
    expect(text('gross')).toContain('₹5,200.00');
    expect(element.textContent).toContain('This is not the amount retained');
    expect(element.querySelectorAll('tbody tr')).toHaveLength(1);
  });

  it('shows an empty state when there are no payments', async () => {
    const { element } = await render(() => of(totals), { ...recent, items: [], total: 0 });

    expect(element.textContent).toContain('No payments yet');
  });

  it('shows an error and loads again on retry', async () => {
    let calls = 0;
    const { fixture, element, text } = await render(() =>
      ++calls === 1 ? throwError(() => new Error('down')) : of(totals),
    );
    expect(element.querySelector('[role="alert"]')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    await fixture.whenStable();

    expect(text('total')).toBe('6');
  });
});
