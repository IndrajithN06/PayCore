import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Component } from '@angular/core';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { guestGuard, memberGuard, safeReturnUrl, signedInGuard } from './guards';
import { MembershipService } from './membership.service';
import { AUTH_CLIENT } from './supabase-client';
import { fakeAuthClient, fakeSession } from './testing';

@Component({ template: 'screen' })
class Screen {}

const routes = [
  { path: '', component: Screen, canActivate: [memberGuard] },
  { path: 'payments/:id', component: Screen, canActivate: [memberGuard] },
  { path: 'login', component: Screen, canActivate: [guestGuard] },
  { path: 'onboarding', component: Screen, canActivate: [signedInGuard] },
];

function setup(session: ReturnType<typeof fakeSession> | null) {
  const fake = fakeAuthClient(session);
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes),
      provideHttpClient(withInterceptors([authInterceptor])),
      provideHttpClientTesting(),
      { provide: AUTH_CLIENT, useValue: fake.asAuthClient },
    ],
  });
  return {
    fake,
    http: TestBed.inject(HttpTestingController),
    router: TestBed.inject(Router),
    auth: TestBed.inject(AuthService),
  };
}

/** Lets pending promises and navigations run. */
const settle = () => new Promise((resolve) => setTimeout(resolve));

const member = { merchant: { id: 'm', name: 'Asha Stores' }, role: 'Owner' };

describe('AuthService', () => {
  it('restores a saved session', async () => {
    const { auth } = setup(fakeSession());
    await auth.ready;

    expect(auth.userId()).toBe('user-1');
    expect(await auth.accessToken()).toBe('token-1');
  });

  it('signs in, and explains a wrong password', async () => {
    const { auth } = setup(null);
    await auth.ready;

    await expect(auth.signIn('a@example.test', 'wrong')).rejects.toThrow('not correct');
    await auth.signIn('a@example.test', 'correct-password');

    expect(auth.userId()).toBe('user-1');
  });

  it('says when registration needs the email to be confirmed', async () => {
    const { auth, fake } = setup(null);
    expect(await auth.signUp('a@example.test', 'long-enough')).toBe(true);

    fake.client.signUp.mockResolvedValueOnce({ data: { session: fakeSession() }, error: null });
    expect(await auth.signUp('a@example.test', 'long-enough')).toBe(false);
    expect(auth.userId()).toBe('user-1');
  });

  it('signs out and returns to the sign-in screen', async () => {
    const { auth, fake, router } = setup(fakeSession());
    await auth.ready;

    await auth.signOut();

    expect(fake.client.signOut).toHaveBeenCalledWith({ scope: 'local' });
    expect(auth.userId()).toBeNull();
    expect(router.url).toBe('/login');
  });

  it('leaves protected screens when the session ends elsewhere', async () => {
    const { fake, router } = setup(fakeSession());
    await settle();

    fake.emit('SIGNED_OUT', null);
    await settle();

    expect(router.url).toBe('/login');
  });
});

describe('guards', () => {
  it('send a signed-out visitor to sign in, remembering where they were going', async () => {
    const { router } = setup(null);

    await RouterTestingHarness.create('/payments/42');

    expect(router.url).toBe('/login?returnUrl=%2Fpayments%2F42');
  });

  it('send a user without a merchant to onboarding', async () => {
    const { http, router } = setup(fakeSession());
    const opening = RouterTestingHarness.create('/');
    await settle();
    await settle();

    http.expectOne('/api/me').flush({ merchant: null, role: null });
    await opening;

    expect(router.url).toBe('/onboarding');
  });

  it('let a member in, and keep them away from the sign-in screen', async () => {
    const { http, router } = setup(fakeSession());
    const opening = RouterTestingHarness.create('/');
    await settle();
    await settle();
    http.expectOne('/api/me').flush(member);
    const harness = await opening;

    await harness.navigateByUrl('/login');

    expect(router.url).toBe('/');
    expect(TestBed.inject(MembershipService).canCreate()).toBe(true);
  });

  it('forget the merchant when a different user signs in', async () => {
    const { http, fake, auth } = setup(fakeSession());
    await auth.ready;
    const membership = TestBed.inject(MembershipService);
    const loading = membership.load();
    await settle();
    http.expectOne('/api/me').flush(member);
    await loading;

    fake.emit('SIGNED_IN', fakeSession('user-2'));

    expect(membership.merchantName()).toBeNull();
    expect(membership.canCreate()).toBe(false);
  });

  it('only return to paths inside the app', () => {
    expect(safeReturnUrl('/payments/1')).toBe('/payments/1');
    for (const unsafe of [null, 'https://evil.test', '//evil.test', '/login']) {
      expect(safeReturnUrl(unsafe)).toBe('/');
    }
  });
});

describe('authInterceptor', () => {
  async function call(url: string, session: ReturnType<typeof fakeSession> | null) {
    const context = setup(session);
    await context.auth.ready;
    const result = { value: undefined as unknown, status: 0 };
    TestBed.inject(HttpClient)
      .get(url)
      .subscribe({
        next: (value) => (result.value = value),
        error: (error) => (result.status = error.status),
      });
    await settle();
    return { ...context, result };
  }

  const reject = { status: 401, statusText: 'Unauthorized' };

  it('adds the token to our API', async () => {
    const { http } = await call('/api/payments', fakeSession());

    const sent = http.expectOne('/api/payments').request;
    expect(sent.headers.get('Authorization')).toBe('Bearer token-1');
  });

  it('never sends the token anywhere else', async () => {
    for (const url of ['https://evil.test/api/payments', '//evil.test/api/x', '/config.json']) {
      TestBed.resetTestingModule();
      const { http } = await call(url, fakeSession());

      expect(http.expectOne(url).request.headers.has('Authorization')).toBe(false);
    }
  });

  it('refreshes once after a 401 and repeats the request', async () => {
    const { http, result } = await call('/api/payments', fakeSession());

    http.expectOne('/api/payments').flush('', reject);
    await settle();
    const retry = http.expectOne('/api/payments');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer token-2');
    retry.flush({ ok: true });

    expect(result.value).toEqual({ ok: true });
  });

  it('ends an expired session when the retry is also rejected', async () => {
    const { http, router, auth, result } = await call('/api/payments', fakeSession());

    http.expectOne('/api/payments').flush('', reject);
    await settle();
    http.expectOne('/api/payments').flush('', reject);
    await settle();

    expect(result.status).toBe(401);
    expect(auth.userId()).toBeNull();
    expect(router.url).toBe('/login?reason=expired');
  });
});
