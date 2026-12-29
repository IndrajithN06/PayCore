import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import {
  provideRouter,
  withInMemoryScrolling,
  withViewTransitions,
  ViewTransitionInfo,
} from '@angular/router';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { AUTH_CLIENT, createAuthClient } from './core/auth/supabase-client';
import { APP_CONFIG, AppConfig } from './core/config';

/** A filter or page change stays on the same screen, so it is not animated as a new one. */
function onlyBetweenPages({ transition, from, to }: ViewTransitionInfo): void {
  const path = (snapshot: typeof from): string =>
    snapshot.url.map((segment) => segment.path).join('/') +
    (snapshot.firstChild ? `/${path(snapshot.firstChild)}` : '');

  if (path(from) === path(to)) {
    // Switched off with a class: skipping the transition makes Angular log an error.
    const root = document.documentElement;
    root.classList.add('same-page');
    transition.finished.finally(() => root.classList.remove('same-page'));
  }
}

export function appConfig(config: AppConfig): ApplicationConfig {
  return {
    providers: [
      provideBrowserGlobalErrorListeners(),
      provideRouter(
        routes,
        // A new page starts at the top; Back returns to where you were.
        withInMemoryScrolling({ scrollPositionRestoration: 'enabled' }),
        withViewTransitions({
          skipInitialTransition: true,
          onViewTransitionCreated: onlyBetweenPages,
        }),
      ),
      provideHttpClient(withInterceptors([authInterceptor])),
      { provide: APP_CONFIG, useValue: config },
      { provide: AUTH_CLIENT, useFactory: () => createAuthClient(config) },
    ],
  };
}
