import { HttpErrorResponse } from '@angular/common/http';
import { Observable, OperatorFunction, catchError, map, of, scan, startWith } from 'rxjs';

/** What a screen is showing. A screen is always in exactly one of these. */
export type LoadState<T> =
  | { kind: 'loading' }
  | { kind: 'loaded'; data: T; refreshing?: boolean }
  | { kind: 'not-found' }
  | { kind: 'error'; message: string };

export function toLoadState<T>(request: Observable<T>): Observable<LoadState<T>> {
  return request.pipe(
    map((data): LoadState<T> => ({ kind: 'loaded', data })),
    startWith<LoadState<T>>({ kind: 'loading' }),
    // Turned into a value, so that one failed request does not end the stream.
    catchError((error: unknown) => of<LoadState<T>>(toFailure(error))),
  );
}

function toFailure<T>(error: unknown): LoadState<T> {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      return { kind: 'not-found' };
    }

    if (error.status === 429) {
      return { kind: 'error', message: 'Too many requests. Wait a minute, then try again.' };
    }

    // 0 means no response at all. The dev proxy answers 5xx when the API is down.
    if (error.status === 0 || error.status >= 500) {
      return {
        kind: 'error',
        message: 'Could not get a response from the PayCore API. Check that it is running.',
      };
    }
  }

  return { kind: 'error', message: 'The request could not be completed.' };
}

/**
 * For reloading the same screen: keeps the current content, marked as
 * refreshing, instead of replacing it with a placeholder and losing the
 * reader's place.
 */
export function keepWhileLoading<T>(): OperatorFunction<LoadState<T>, LoadState<T>> {
  return scan((previous: LoadState<T>, next: LoadState<T>): LoadState<T> =>
    next.kind === 'loading' && previous.kind === 'loaded'
      ? { ...previous, refreshing: true }
      : next,
  );
}
