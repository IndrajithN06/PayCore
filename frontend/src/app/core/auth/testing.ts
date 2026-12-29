// A stand-in for Supabase Auth, for specs only.
import type { AuthClient } from './supabase-client';

export function fakeSession(userId = 'user-1', token = 'token-1') {
  return { access_token: token, user: { id: userId, email: `${userId}@example.test` } };
}

type Session = ReturnType<typeof fakeSession>;

export function fakeAuthClient(initial: Session | null = null) {
  let session = initial;
  let listener: (event: string, session: Session | null) => void = () => {};

  const client = {
    getSession: vi.fn(async () => ({ data: { session }, error: null })),
    onAuthStateChange: vi.fn((callback: typeof listener) => {
      listener = callback;
      return { data: { subscription: { unsubscribe: () => {} } } };
    }),
    signInWithPassword: vi.fn(async ({ password }: { email: string; password: string }) => {
      if (password !== 'correct-password') {
        return { data: { session: null }, error: { message: 'Invalid login credentials' } };
      }
      session = fakeSession();
      return { data: { session }, error: null };
    }),
    signUp: vi.fn(async () => ({
      data: { session: null as Session | null },
      error: null as { message: string } | null,
    })),
    signOut: vi.fn(async () => {
      session = null;
      return { error: null };
    }),
    refreshSession: vi.fn(async () => {
      session = session && { ...session, access_token: 'token-2' };
      return { data: { session }, error: null as { message: string } | null };
    }),
  };

  return {
    client,
    asAuthClient: client as unknown as AuthClient,
    emit(event: string, next: Session | null) {
      session = next;
      listener(event, next);
    },
  };
}
