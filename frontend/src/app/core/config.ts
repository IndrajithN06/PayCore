import { InjectionToken } from '@angular/core';

/** Public settings, read from /config.json when the app starts. Nothing secret belongs here. */
export interface AppConfig {
  supabaseUrl: string;
  supabasePublishableKey: string;
}

export const APP_CONFIG = new InjectionToken<AppConfig>('APP_CONFIG');

/** True for keys that must never be shipped to a browser. */
export function isSecretKey(key: string): boolean {
  if (key.startsWith('sb_secret_')) {
    return true;
  }
  const payload = key.split('.')[1];
  if (!payload) {
    return false;
  }
  try {
    return JSON.parse(atob(payload.replace(/-/g, '+').replace(/_/g, '/'))).role === 'service_role';
  } catch {
    return false;
  }
}

/** Returns the problem with a configuration as text, or null when it is usable. */
export function configProblem(config: Partial<AppConfig> | null): string | null {
  const url = config?.supabaseUrl ?? '';
  const key = config?.supabasePublishableKey ?? '';

  if (!url || !key || url.includes('<') || key.includes('<')) {
    return 'Copy public/config.example.json to public/config.json and fill in your Supabase project URL and publishable key.';
  }
  if (isSecretKey(key)) {
    return 'public/config.json contains a secret key. Use the publishable key, and rotate the secret key now.';
  }
  return null;
}
