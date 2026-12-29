import { configProblem } from './config';

const jwt = (role: string) => `x.${btoa(JSON.stringify({ role }))}.y`;

describe('configProblem', () => {
  const supabaseUrl = 'https://abc.supabase.co';

  it('accepts a publishable or anon key', () => {
    for (const key of ['sb_publishable_123', jwt('anon')]) {
      expect(configProblem({ supabaseUrl, supabasePublishableKey: key })).toBeNull();
    }
  });

  it('explains missing or placeholder settings', () => {
    expect(configProblem(null)).toContain('config.example.json');
    expect(configProblem({ supabaseUrl: 'https://<ref>.supabase.co' })).toContain('config');
  });

  it('refuses to start with a secret key', () => {
    for (const key of ['sb_secret_123', jwt('service_role')]) {
      expect(configProblem({ supabaseUrl, supabasePublishableKey: key })).toContain('secret key');
    }
  });
});
