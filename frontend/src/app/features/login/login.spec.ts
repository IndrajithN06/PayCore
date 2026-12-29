import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AUTH_CLIENT } from '../../core/auth/supabase-client';
import { fakeAuthClient, fakeSession } from '../../core/auth/testing';
import { Onboarding } from '../onboarding/onboarding';
import { Register } from '../register/register';
import { Login } from './login';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';

const settle = () => new Promise((resolve) => setTimeout(resolve));

async function open(url: string, http: object = {}, session = false) {
  const fake = fakeAuthClient(session ? fakeSession() : null);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([
        { path: 'login', component: Login },
        { path: 'register', component: Register },
        { path: 'onboarding', component: url === '/onboarding' ? Onboarding : Blank },
        { path: '**', children: [] },
      ]),
      { provide: AUTH_CLIENT, useValue: fake.asAuthClient },
      { provide: HttpClient, useValue: http },
    ],
  });
  const harness = await RouterTestingHarness.create(url);
  const element = harness.routeNativeElement as HTMLElement;

  const type = (name: string, value: string) => {
    const input = element.querySelector<HTMLInputElement>(name)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const submit = async () => {
    element.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await settle();
    await harness.fixture.whenStable();
  };

  return { fake, element, type, submit, router: TestBed.inject(Router) };
}

import { Component } from '@angular/core';

@Component({ template: '' })
class Blank {}

describe('Login', () => {
  it('validates before calling Supabase', async () => {
    const { element, submit, fake } = await open('/login');

    await submit();

    expect(element.textContent).toContain('Enter a valid email address');
    expect(fake.client.signInWithPassword).not.toHaveBeenCalled();
  });

  it('shows why sign-in failed', async () => {
    const { element, type, submit } = await open('/login');
    type('[type="email"]', 'a@example.test');
    type('[type="password"]', 'wrong');

    await submit();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('not correct');
  });

  it('returns to the page the visitor wanted', async () => {
    const { type, submit, router } = await open('/login?returnUrl=%2Fpayments');
    type('[type="email"]', 'a@example.test');
    type('[type="password"]', 'correct-password');

    await submit();

    expect(router.url).toBe('/payments');
  });

  it('says when a session has expired', async () => {
    const { element } = await open('/login?reason=expired');

    expect(element.textContent).toContain('Your session ended');
  });
});

describe('Login, already open', () => {
  it('shows the expiry message when the reason is added later', async () => {
    const { element, router } = await open('/login');

    await router.navigateByUrl('/login?reason=expired');
    await settle();

    expect(element.textContent).toContain('Your session ended');
  });
});

describe('Register', () => {
  it('requires matching passwords of eight characters', async () => {
    const { element, type, submit, fake } = await open('/register');
    type('[type="email"]', 'a@example.test');
    type('[formcontrolname="password"]', 'short');
    type('[formcontrolname="repeat"]', 'other');

    await submit();

    expect(element.textContent).toContain('at least 8 characters');
    expect(element.textContent).toContain('do not match');
    expect(fake.client.signUp).not.toHaveBeenCalled();
  });

  it('asks for email confirmation when Supabase requires it', async () => {
    const { element, type, submit } = await open('/register');
    type('[type="email"]', 'a@example.test');
    type('[formcontrolname="password"]', 'long-enough');
    type('[formcontrolname="repeat"]', 'long-enough');

    await submit();

    expect(element.textContent).toContain('Check your email');
  });
});

describe('Onboarding', () => {
  const none = () => of({ merchant: null, role: null });

  it('creates the business and opens the app', async () => {
    const post = vi.fn(() => of({ merchant: { id: 'm', name: 'Asha' }, role: 'Owner' }));
    const { type, submit, router } = await open('/onboarding', { get: none, post }, true);
    await settle();
    type('[autocomplete="organization"]', '  Asha  ');

    await submit();

    expect(post).toHaveBeenCalledWith('/api/onboarding/merchant', { name: 'Asha' });
    expect(router.url).toBe('/');
  });

  it('shows an error when creation fails', async () => {
    const post = () => throwError(() => new HttpErrorResponse({ status: 500 }));
    const { element, type, submit } = await open('/onboarding', { get: none, post }, true);
    await settle();
    type('[autocomplete="organization"]', 'Asha');

    await submit();

    expect(element.textContent).toContain('could not be created');
  });
});
