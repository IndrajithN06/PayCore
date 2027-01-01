# Security review, P1 (2026-12-30)

A review of the code and configuration by reading it and testing it. It is not a penetration test.

## Checked and in place
| Area | Finding |
|---|---|
| Tokens | ES256/RS256 only, issuer, audience, expiry, signing key, user id, role; anonymous tokens refused |
| Tenant isolation | Every store method takes the merchant from our database, never from the request; tested |
| Roles | Sign-in required by default; only Owner and Admin create |
| SQL injection | All queries go through EF Core with parameters |
| Database | Private schema, row level security against browser roles, API role cannot delete or alter |
| Errors | No stack traces or internal messages in responses; tested |
| Secrets | None in the repository or its history; only the publishable key reaches the browser |
| Dependencies | No known vulnerabilities (NuGet and npm) on this date |
| Redirects | The sign-in return address must be a path inside the app |

## Fixed in this phase
| Finding | Fix |
|---|---|
| No limit on request rate | Per user or address, tighter for changes, `429` with `Retry-After` |
| Responses could be cached | `Cache-Control: no-store` on all of them |
| Missing browser protections | `nosniff`, frame, referrer and content policy headers; HSTS outside Development |
| Request bodies up to 30 MB accepted | 16 KB |
| Server software announced | `Server` header removed |
| No way to tell that the database is unreachable | `/health/ready` |
| Nothing checked changes automatically | GitHub Actions, with warnings and vulnerable packages failing the build |

## Open, to do when deploying
- Set `AllowedHosts` to the API's host name (it is `*`).
- Turn `ForwardedHeaders:Enabled` on, then **verify on the host** that the last `X-Forwarded-For`
  entry is the visitor. With a second proxy in front, everyone would share one rate limit.
- Give the frontend its own content policy. Supabase keeps the session in `localStorage`, so a
  script injected into the page could read it.

## Accepted for now
- A token stays valid until it expires, also after sign-out.
- Anyone who can confirm an email address can create a merchant. Today only project team members
  receive that email.
- Rate limits are per process and reset on restart. One instance only.
- Tenant isolation rests on the queries, not on row level security.

## Not done
- No audit log of who did what. Needed once money commands exist (P2).
- Supabase settings were not changed. CAPTCHA is off; minimum password length there was not checked
  (the app asks for 8, but a direct call to Supabase is not bound by the app).
- Token expiry has automated tests. The live check against the real project was run by hand on
  2026-12-30, as reported by the project owner.
