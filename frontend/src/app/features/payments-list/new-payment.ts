import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { PaymentsApi } from '../../core/payments/payments-api';
import { toPaise } from './rupees';

/** Records a payment request. No money moves. Shown only to owners and admins. */
@Component({
  selector: 'app-new-payment',
  imports: [ReactiveFormsModule],
  template: `<section class="card card__body">
    <h2>New payment</h2>
    <p class="muted">Records a request for payment in the Created state. No money moves.</p>
    @if (error()) {
      <p class="notice notice--critical" role="alert">{{ error() }}</p>
    }
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <label class="input">
        Amount in rupees
        <input type="text" inputmode="decimal" formControlName="amount" placeholder="2000.00" />
      </label>
      <label class="input">
        Order ID (a UUID, optional)
        <input type="text" formControlName="orderId" placeholder="Generated if left empty" />
      </label>
      <div class="actions">
        <button type="submit" class="button button--primary" [disabled]="busy()">
          {{ busy() ? 'Creating…' : 'Create payment' }}
        </button>
        <button type="button" class="button" (click)="closed.emit()">Cancel</button>
      </div>
    </form>
  </section>`,
  styles: `
    section {
      display: grid;
      gap: var(--space-3);
      max-width: 30rem;
    }
    .actions {
      display: flex;
      gap: var(--space-2);
    }
  `,
})
export class NewPayment {
  private readonly api = inject(PaymentsApi);
  private readonly router = inject(Router);

  readonly closed = output<void>();
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = new FormGroup({
    amount: new FormControl('', { nonNullable: true }),
    orderId: new FormControl('', { nonNullable: true }),
  });

  protected submit(): void {
    const { amount, orderId } = this.form.getRawValue();
    const paise = toPaise(amount);
    this.error.set('');
    if (paise === null) {
      this.error.set('Enter an amount above zero, with at most two decimals.');
      return;
    }
    // There are no idempotency keys yet, so a second click must not send again.
    if (this.busy()) {
      return;
    }
    this.busy.set(true);

    this.api
      .create({ orderId: orderId.trim() || crypto.randomUUID(), amount: paise, currency: 'INR' })
      .subscribe({
        next: (payment) => void this.router.navigate(['/payments', payment.id]),
        error: (error: HttpErrorResponse) => {
          this.busy.set(false);
          this.error.set(
            error.status === 400
              ? 'The order ID must be a UUID.'
              : error.status === 403
                ? 'Your role cannot create payments.'
                : error.status === 429
                  ? 'Too many requests. Nothing was created. Wait a minute, then try again.'
                  : 'The result is unknown. Check the list before trying again.',
          );
        },
      });
  }
}
