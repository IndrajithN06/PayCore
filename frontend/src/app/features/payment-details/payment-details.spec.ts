import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject, of, throwError } from 'rxjs';
import { PaymentsApi } from '../../core/payments/payments-api';
import { ID, detail } from '../../testing';
import { PaymentDetails } from './payment-details';

async function render(get: () => unknown, url = `/payments/${ID}`) {
  const requested: string[] = [];
  TestBed.configureTestingModule({
    providers: [
      provideRouter([{ path: 'payments/:id', component: PaymentDetails }]),
      {
        provide: PaymentsApi,
        useValue: {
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
  return { element, text, requested };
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
});
