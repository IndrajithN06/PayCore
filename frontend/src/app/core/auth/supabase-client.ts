import { InjectionToken } from '@angular/core';
import { createClient, SupabaseClient } from '@supabase/supabase-js';
import { AppConfig } from '../config';

/** The part of the Supabase client this app uses: authentication only. No data access. */
export type AuthClient = SupabaseClient['auth'];

export const AUTH_CLIENT = new InjectionToken<AuthClient>('AUTH_CLIENT');

export function createAuthClient(config: AppConfig): AuthClient {
  return createClient(config.supabaseUrl, config.supabasePublishableKey, {
    auth: { persistSession: true, autoRefreshToken: true, detectSessionInUrl: true },
  }).auth;
}
