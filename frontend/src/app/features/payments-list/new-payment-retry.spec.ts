import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NewPayment } from './new-payment';

async function open() {
  TestBed.configureTestingModule({
    providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(NewPayment);
  await fixture.whenStable();
  const element = fixture.nativeElement as HTMLElement;
  const http = TestBed.inject(HttpTestingController);
  const amount = element.querySelector<HTMLInputElement>('[formControlName="amount"]')!;

  const submit = async (rupees: string) => {
    amount.value = rupees;
    amount.dispatchEvent(new Event('input'));
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    return http.expectOne({ method: 'POST', url: '/api/payments' });
  };

  return { fixture, element, submit };
}

describe('NewPayment retries', () => {
  it('sends the same key and order ID again after a lost response', async () => {
    const form = await open();

    const first = await form.submit('10');
    first.error(new ProgressEvent('error'));
    await form.fixture.whenStable();
    expect(form.element.textContent).toContain('check the payments list first');
    const second = await form.submit('10');

    const key = first.request.headers.get('Idempotency-Key');
    expect(key).toMatch(/^[0-9a-f-]{36}$/);
    expect(second.request.headers.get('Idempotency-Key')).toBe(key);
    expect(second.request.body).toEqual(first.request.body);
  });

  it('uses a new key when the amount changes', async () => {
    const form = await open();

    const first = await form.submit('10');
    first.error(new ProgressEvent('error'));
    await form.fixture.whenStable();
    const second = await form.submit('11');

    expect(second.request.headers.get('Idempotency-Key')).not.toBe(
      first.request.headers.get('Idempotency-Key'),
    );
  });
});
