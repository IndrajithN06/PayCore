import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Adds the access token to calls to our own API, and only to those: a token must
 * never be sent to another site.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/')) {
    return next(request);
  }

  const auth = inject(AuthService);
  const withToken = (token: string | null): HttpRequest<unknown> =>
    token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
  const isRejected = (error: unknown) => error instanceof HttpErrorResponse && error.status === 401;
  const giveUp = (error: unknown) =>
    from(auth.expire()).pipe(switchMap(() => throwError(() => error)));

  return from(auth.accessToken()).pipe(
    switchMap((token) => next(withToken(token))),
    catchError((error: unknown) => {
      if (!isRejected(error)) {
        return throwError(() => error);
      }
      // One retry with a new token. Safe for a POST too: a 401 means nothing was done.
      return from(auth.refresh()).pipe(
        switchMap((token) =>
          token
            ? next(withToken(token)).pipe(
                catchError((again: unknown) =>
                  isRejected(again) ? giveUp(again) : throwError(() => again),
                ),
              )
            : giveUp(error),
        ),
      );
    }),
  );
};
