import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import type { Session } from '@supabase/supabase-js';
import { AUTH_CLIENT } from './supabase-client';

/**
 * The only code that talks to Supabase Auth. Supabase checks passwords, stores
 * the session in the browser and refreshes tokens; this exposes the result.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly client = inject(AUTH_CLIENT);
  private readonly router = inject(Router);
  private readonly session = signal<Session | null>(null);

  readonly email = computed(() => this.session()?.user.email ?? null);
  readonly userId = computed(() => this.session()?.user.id ?? null);

  /** Resolves once a session saved by an earlier visit has been read. */
  readonly ready: Promise<void>;

  constructor() {
    this.ready = this.client.getSession().then(
      ({ data }) => this.session.set(data.session),
      () => this.session.set(null),
    );

    // Also fires when another tab signs out or a refresh token stops working.
    this.client.onAuthStateChange((event, session) => {
      this.session.set(session);
      if (event === 'SIGNED_OUT' && !this.router.url.startsWith('/login')) {
        void this.router.navigateByUrl('/login');
      }
    });
  }

  async signIn(email: string, password: string): Promise<void> {
    const { data, error } = await this.client.signInWithPassword({ email, password });
    if (error) {
      throw new Error(readable(error.message));
    }
    this.session.set(data.session);
  }

  /** Returns true when the address must be confirmed by email before signing in. */
  async signUp(email: string, password: string): Promise<boolean> {
    const { data, error } = await this.client.signUp({
      email,
      password,
      options: { emailRedirectTo: `${location.origin}/onboarding` },
    });
    if (error) {
      throw new Error(readable(error.message));
    }
    this.session.set(data.session);
    return data.session === null;
  }

  async signOut(): Promise<void> {
    // Local scope: it works even if Supabase cannot be reached.
    await this.client.signOut({ scope: 'local' });
    this.session.set(null);
    await this.router.navigateByUrl('/login');
  }

  /** The current access token. Supabase refreshes it first if it has expired. */
  async accessToken(): Promise<string | null> {
    const { data } = await this.client.getSession();
    return data.session?.access_token ?? null;
  }

  async refresh(): Promise<string | null> {
    const { data, error } = await this.client.refreshSession();
    return error ? null : (data.session?.access_token ?? null);
  }

  /** The server no longer accepts this session. */
  async expire(): Promise<void> {
    await this.client.signOut({ scope: 'local' });
    this.session.set(null);
    await this.router.navigate(['/login'], { queryParams: { reason: 'expired' } });
  }
}

function readable(message: string): string {
  if (/invalid login credentials/i.test(message)) {
    return 'The email or password is not correct.';
  }
  if (/email not confirmed/i.test(message)) {
    return 'Confirm your email address first, using the link we sent.';
  }
  if (/failed to fetch|network/i.test(message)) {
    return 'Could not reach the sign-in service. Check your connection and try again.';
  }
  return message;
}
