import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject, of, throwError } from 'rxjs';
import { MembershipService } from '../../core/auth/membership.service';
import { PaymentsApi } from '../../core/payments/payments-api';
import { ID, detail } from '../../testing';
import { PaymentDetails } from './payment-details';

async function render(
  get: () => unknown,
  url = `/payments/${ID}`,
  canCreate = false,
  commands: Record<string, unknown> = {},
) {
  const requested: string[] = [];
  TestBed.configureTestingModule({
    providers: [
      provideRouter([{ path: 'payments/:id', component: PaymentDetails }]),
      { provide: MembershipService, useValue: { canCreate: () => canCreate } },
      {
        provide: PaymentsApi,
        useValue: {
          ledger: () => of([]),
          ...commands,
          get: (id: string) => {
            requested.push(id);
            return get();
          },
        },
      },
    ],
  });
  const harness = await RouterTestingHarness.create(url);
  const element = harness.routeNativeElement as HTMLElement;
  const text = (id: string) => element.querySelector(`[data-testid="${id}"]`)?.textContent?.trim();
  const button = (id: string) => element.querySelector<HTMLButtonElement>(`[data-testid="${id}"]`);
  return { element, text, requested, button, harness };
}

describe('PaymentDetails', () => {
  it('shows the money breakdown and history of a partial capture', async () => {
    const { element, text } = await render(() => of(detail()));

    expect(text('authorized')).toBe('₹2,000.00');
    expect(text('captured')).toBe('₹1,200.00');
    expect(text('released')).toBe('₹0.00');
    expect(text('outstanding')).toBe('₹800.00');
    expect(element.textContent).toContain('Release awaiting confirmation');
    expect(element.querySelectorAll('tbody tr')).toHaveLength(2);
    expect(element.textContent).not.toContain('Reconciliation required');
  });

  it('warns when reconciliation is required', async () => {
    const { element } = await render(() => of(detail({ captureNeedsReconciliation: true })));

    expect(element.textContent).toContain('Reconciliation required');
  });

  it('does not call an unconfirmed capture a failure', async () => {
    const { element } = await render(() =>
      of(detail({ status: 'Authorized', releaseStatus: 'None', pendingCaptureAmount: 120000 })),
    );

    expect(element.textContent).toContain('Capture outcome unconfirmed');
    expect(element.textContent).not.toContain('Payment failed');
  });

  it('shows failure reasons', async () => {
    const { element } = await render(() =>
      of(
        detail({
          status: 'Failed',
          releaseStatus: 'Failed',
          failureReason: 'Card declined.',
          releaseFailureReason: 'Provider refused.',
        }),
      ),
    );

    expect(element.textContent).toContain('Card declined.');
    expect(element.textContent).toContain('Provider refused.');
  });

  it('shows loading while waiting', async () => {
    const { element } = await render(() => new Subject());

    expect(element.textContent).toContain('Loading payment');
  });

  it('shows not found for a 404', async () => {
    const { element } = await render(() =>
      throwError(() => new HttpErrorResponse({ status: 404 })),
    );

    expect(element.textContent).toContain('Payment not found');
  });

  it('does not request something that is not an id', async () => {
    const { element, requested } = await render(() => of(detail()), '/payments/abc');

    expect(element.textContent).toContain('Payment not found');
    expect(requested).toEqual([]);
  });

  it('shows an error when the request fails', async () => {
    const { element } = await render(() => throwError(() => new HttpErrorResponse({ status: 0 })));

    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'Could not get a response',
    );
  });

  const created = () => of(detail({ status: 'Created', releaseStatus: 'None' }));
  const authorized = () => of(detail({ status: 'Authorized', releaseStatus: 'None' }));

  it('offers authorize for a new payment, and void for an authorized one', async () => {
    const first = await render(created, `/payments/${ID}`, true);
    expect(first.button('authorize')).not.toBeNull();
    expect(first.button('void')).toBeNull();

    TestBed.resetTestingModule();
    const second = await render(authorized, `/payments/${ID}`, true);
    expect(second.button('void')).not.toBeNull();
    expect(second.button('authorize')).toBeNull();
  });

  it('offers no actions to someone who may only read', async () => {
    const { button } = await render(created);

    expect(button('authorize')).toBeNull();
  });

  it('sends the chosen test token and reads the payment again', async () => {
    const tokens: string[] = [];
    const page = await render(created, `/payments/${ID}`, true, {
      authorize: (_: string, token: string) => {
        tokens.push(token);
        return of(detail());
      },
    });

    page.button('authorize-decline')!.click();
    await page.harness.fixture.whenStable();

    expect(tokens).toEqual(['tok_decline']);
    expect(page.requested).toHaveLength(2);
  });

  it('explains a conflict and shows the current state', async () => {
    const page = await render(authorized, `/payments/${ID}`, true, {
      void: () => throwError(() => new HttpErrorResponse({ status: 409 })),
    });

    page.button('void')!.click();
    await page.harness.fixture.whenStable();

    expect(page.element.textContent).toContain('no longer allows that');
    expect(page.requested).toHaveLength(2);
  });

  it('captures the typed amount, or everything when left empty', async () => {
    const amounts: number[] = [];
    const page = await render(authorized, `/payments/${ID}`, true, {
      capture: (_: string, amount: number) => {
        amounts.push(amount);
        return of(detail());
      },
    });
    const input = () =>
      page.element.querySelector<HTMLInputElement>('[data-testid="capture-amount"]')!;

    input().value = '1200';
    page.button('capture')!.click();
    await page.harness.fixture.whenStable();
    input().value = '';
    page.button('capture')!.click();
    await page.harness.fixture.whenStable();

    expect(amounts).toEqual([120000, 200000]);
  });

  it('does not send more than the hold', async () => {
    const page = await render(authorized, `/payments/${ID}`, true);

    page.element.querySelector<HTMLInputElement>('[data-testid="capture-amount"]')!.value = '2001';
    page.button('capture')!.click();
    await page.harness.fixture.whenStable();

    expect(page.element.textContent).toContain('no more than the authorized amount');
  });

  it('shows the ledger lines of a capture', async () => {
    const posting = {
      id: 'p1',
      kind: 'Capture',
      amount: 120000,
      currency: 'INR',
      createdAt: '2026-12-28T10:02:00Z',
      entries: [
        { account: 'ProviderClearing', direction: 'Debit', amount: 120000 },
        { account: 'MerchantPayable', direction: 'Credit', amount: 120000 },
      ],
    };
    const page = await render(() => of(detail()), `/payments/${ID}`, false, {
      ledger: () => of([posting]),
    });

    const lines = [...page.element.querySelectorAll('[data-testid="ledger-line"]')].map((row) =>
      row.textContent!.replace(/\s+/g, ' ').trim(),
    );
    expect(lines).toEqual(['Provider clearing ₹1,200.00 —', 'Merchant payable — ₹1,200.00']);
  });
});
