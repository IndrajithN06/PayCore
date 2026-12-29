import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { routes } from './app.routes';
import { AUTH_CLIENT } from './core/auth/supabase-client';
import { fakeAuthClient, fakeSession } from './core/auth/testing';

function setup(signedIn: boolean) {
  const me = { merchant: { id: 'm', name: 'Asha Stores' }, role: 'Owner' };
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes),
      { provide: HttpClient, useValue: { get: () => of(me) } },
      {
        provide: AUTH_CLIENT,
        useValue: fakeAuthClient(signedIn ? fakeSession() : null).asAuthClient,
      },
    ],
  });
}

describe('App', () => {
  it('shows the navigation, merchant and sign-out to a member', async () => {
    setup(true);
    const harness = await RouterTestingHarness.create('/nowhere');
    const element = harness.routeNativeElement as HTMLElement;

    expect([...element.querySelectorAll('nav a')].map((a) => a.getAttribute('href'))).toEqual([
      '/',
      '/payments',
    ]);
    expect(element.textContent).toContain('Asha Stores');
    expect(element.textContent).toContain('Page not found');
    expect(element.querySelector('[data-testid="sign-out"]')).not.toBeNull();
  });

  it.each(['/', '/payments', '/payments/1', '/onboarding', '/anything'])(
    'keeps a signed-out visitor out of %s',
    async (url) => {
      setup(false);
      await RouterTestingHarness.create(url);

      expect(TestBed.inject(Router).url.startsWith('/login')).toBe(true);
    },
  );
});
