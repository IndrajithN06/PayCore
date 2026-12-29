import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { MembershipService } from './membership.service';

// Guards decide which screen to show. They are not security: the API is.

/** A path inside this app, so a crafted link cannot send someone elsewhere after sign-in. */
export function safeReturnUrl(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') && !value.startsWith('/login')
    ? value
    : '/';
}

export const signedInGuard: CanActivateFn = async (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.ready;

  return auth.userId()
    ? true
    : router.createUrlTree(['/login'], {
        queryParams: state.url === '/' ? {} : { returnUrl: state.url },
      });
};

/** For the screens that show payments: signed in, and a member of a merchant. */
export const memberGuard: CanActivateFn = async (_route, state) => {
  const auth = inject(AuthService);
  const membership = inject(MembershipService);
  const router = inject(Router);
  await auth.ready;

  if (!auth.userId()) {
    return router.createUrlTree(['/login'], {
      queryParams: state.url === '/' ? {} : { returnUrl: state.url },
    });
  }

  try {
    return (await membership.load()).merchant ? true : router.createUrlTree(['/onboarding']);
  } catch {
    // The onboarding screen explains the failure and offers to try again.
    return router.createUrlTree(['/onboarding']);
  }
};

export const guestGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.ready;

  return auth.userId() ? router.createUrlTree(['/']) : true;
};
