# 0008: Supabase Auth, verified by the API, with merchant scoping

Date: 2026-12-29. Status: accepted.

## Context
Merchants must sign in, and must never see each other's payments. Hosting must be free.

## Options
- Build sign-in ourselves (ASP.NET Identity), or use Supabase Auth.
- Verify tokens with a shared secret, by asking Supabase on each request, or with public keys.
- Take the merchant from the request, from token claims, or from our own table.
- Separate merchants in queries, with row level security per merchant, or both.

## Choice
- Supabase Auth owns credentials and sessions. The browser uses only the publishable key.
- The API verifies each token itself: ES256 or RS256 against the project's public keys, issuer,
  audience, expiry, a user id, role `authenticated`, not anonymous.
- The merchant and role come from `merchant_users`, looked up by the token's `sub`. No merchant id
  from the browser is read.
- Every store method takes a merchant id. Another merchant's payment is `404`; no membership is `403`.
- Endpoints require sign-in by default. Owner, Admin and Viewer read; only Owner and Admin create.

## Trade-offs
- A token stays valid until it expires, even after sign-out. Keep the lifetime short.
- One database lookup per request for membership. Changes to roles apply at once.
- Isolation rests on the queries, checked by tests. Row level security here does not separate
  merchants; doing that too would need a per-request database setting.
- No invitations, so only the Owner exists unless rows are added by hand.
- No rate limiting.
