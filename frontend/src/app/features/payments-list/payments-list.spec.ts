import { TestBed } from '@angular/core/testing';
import { Router, convertToParamMap, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject, of, throwError } from 'rxjs';
import { MembershipService } from '../../core/auth/membership.service';
import { PaymentList, PaymentListQuery } from '../../core/payments/payment.models';
import { PaymentsApi } from '../../core/payments/payments-api';
import { ID, summary } from '../../testing';
import { PaymentsList, toQuery } from './payments-list';

const twoPages: PaymentList = { items: [summary()], page: 1, pageSize: 10, total: 15 };

async function render(
  list: (query: PaymentListQuery) => unknown,
  url = '/payments',
  canCreate = false,
) {
  const calls: PaymentListQuery[] = [];
  TestBed.configureTestingModule({
    providers: [
      provideRouter([
        { path: 'payments', component: PaymentsList },
        { path: 'payments/:id', children: [] },
      ]),
      { provide: MembershipService, useValue: { canCreate: () => canCreate } },
      {
        provide: PaymentsApi,
        useValue: {
          list: (query: PaymentListQuery) => {
            calls.push(query);
            return list(query);
          },
        },
      },
    ],
  });
  const harness = await RouterTestingHarness.create(url);
  const element = harness.routeNativeElement as HTMLElement;
  const find = <T extends Element>(selector: string) => element.querySelector<T>(selector)!;

  const choose = async (testId: string, value: string) => {
    const select = find<HTMLSelectElement>(`[data-testid="${testId}"]`);
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
  };

  return { harness, element, find, choose, calls, router: TestBed.inject(Router) };
}

describe('PaymentsList', () => {
  it('shows each payment with its amount and statuses', async () => {
    const { element } = await render(() =>
      of({ ...twoPages, items: [summary({ captureNeedsReconciliation: true })] }),
    );

    const row = element.querySelector('tbody tr')!.textContent!;
    for (const expected of [
      `…${ID.slice(-8)}`,
      '₹2,000.00',
      'INR',
      'Captured',
      'Pending',
      'Needs reconciliation',
    ]) {
      expect(row).toContain(expected);
    }
  });

  it('keeps the full ids available on hover', async () => {
    const { find } = await render(() => of(twoPages));

    expect(find<HTMLAnchorElement>('tbody a').title).toBe(ID);
  });

  it('shows loading, empty and error states', async () => {
    const loading = await render(() => new Subject());
    expect(loading.element.textContent).toContain('Loading payments');

    TestBed.resetTestingModule();
    const empty = await render(() => of({ items: [], page: 1, pageSize: 10, total: 0 }));
    expect(empty.element.textContent).toContain('No payments found');

    TestBed.resetTestingModule();
    const failed = await render(() => throwError(() => new Error('down')));
    expect(failed.element.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('puts the filter and page size in the URL and returns to page 1', async () => {
    const { choose, calls, router } = await render(() => of(twoPages), '/payments?page=2');

    await choose('status-filter', 'Failed');
    expect(calls.at(-1)).toEqual({ status: 'Failed', page: 1, pageSize: 10 });
    expect(router.url).toContain('status=Failed');

    await choose('page-size', '50');
    expect(calls.at(-1)).toEqual({ status: 'Failed', page: 1, pageSize: 50 });
  });

  it('moves between pages and disables the buttons at each end', async () => {
    const { harness, find, calls } = await render((query) => of({ ...twoPages, page: query.page }));
    expect(find<HTMLButtonElement>('[data-testid="previous"]').disabled).toBe(true);

    find<HTMLButtonElement>('[data-testid="next"]').click();
    await harness.fixture.whenStable();

    expect(calls.at(-1)?.page).toBe(2);
    expect(find<HTMLButtonElement>('[data-testid="next"]').disabled).toBe(true);
  });

  it('offers the first page when the requested one is past the end', async () => {
    const { element } = await render(
      () => of({ ...twoPages, items: [], page: 9 }),
      '/payments?page=9',
    );

    expect(element.textContent).toContain('This page is empty');
  });

  it('opens the details of the clicked row', async () => {
    const { harness, find, router } = await render(() => of(twoPages));

    find<HTMLTableRowElement>('tbody tr').click();
    await harness.fixture.whenStable();

    expect(router.url).toBe(`/payments/${ID}`);
  });

  it('keeps the current rows while the next page loads, and blocks paging', async () => {
    const next = new Subject<PaymentList>();
    const { harness, element, find } = await render((query) =>
      query.page === 1 ? of(twoPages) : next,
    );

    find<HTMLButtonElement>('[data-testid="next"]').click();
    await harness.fixture.whenStable();

    expect(element.querySelectorAll('tbody tr')).toHaveLength(1);
    expect(find('.table-wrap').getAttribute('aria-busy')).toBe('true');
    expect(find<HTMLButtonElement>('[data-testid="next"]').disabled).toBe(true);
  });

  it('offers a new payment only to those who may create one', async () => {
    const viewer = await render(() => of(twoPages));
    expect(viewer.element.querySelector('[data-testid="new-payment"]')).toBeNull();

    TestBed.resetTestingModule();
    const owner = await render(() => of(twoPages), '/payments', true);
    expect(owner.element.querySelector('[data-testid="new-payment"]')).not.toBeNull();
  });

  it('ignores invalid values in the URL', () => {
    const query = toQuery(convertToParamMap({ status: 'captured', page: '-3', pageSize: '7' }));

    expect(query).toEqual({ status: null, page: 1, pageSize: 10 });
  });
});
