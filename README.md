# PayCore

A small payment gateway: a .NET API and an Angular dashboard that create, authorize, capture and
void payments, and record captured money in a double-entry ledger.

It is a learning and portfolio project. **The bank is simulated and no real money moves.**

## What it shows
- A payment state machine that refuses impossible moves, such as capturing twice.
- Idempotent payment creation: a retried request does not create a second payment.
- A balanced, append-only ledger that the database itself checks.
- Merchants who cannot see or change each other's data.
- Concurrent commands that end in a clean `409`, not in corrupted state.

## Technology
| Part | Used |
|---|---|
| API | .NET 10, ASP.NET Core minimal APIs, EF Core, Npgsql |
| Database | PostgreSQL 17 (Docker locally, Supabase when hosted) |
| Sign-in | Supabase Auth; the API verifies each token itself |
| Dashboard | Angular 22, TypeScript |
| Tests and CI | xUnit, Testcontainers, Vitest, GitHub Actions |

## Architecture
```
Angular dashboard ──HTTPS /api──▶ ASP.NET Core API ──▶ PostgreSQL
        │                          │         │
        └──── sign in ────▶ Supabase Auth    └─▶ MockBank (inside the API)
```
| Project | Holds |
|---|---|
| `backend/src/PayCore.Domain` | Payment and ledger rules. Depends on nothing |
| `backend/src/PayCore.Infrastructure` | EF Core, stores, the mock bank |
| `backend/src/PayCore.Api` | Endpoints, sign-in, authorization, errors |
| `backend/tests` | Domain tests, and API tests against a real PostgreSQL |
| `frontend` | Angular dashboard |

A request passes: security headers, authentication, rate limit, authorization, endpoint, service,
store. The merchant always comes from the signed-in user's membership, never from the request.

## Payment lifecycle
```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Authorized: authorize (approved)
    Created --> Failed: authorize (declined)
    Authorized --> Captured: capture, full or part
    Authorized --> Voided: void
```
- **Authorize** holds the money. **Capture** takes it, once. **Void** cancels the hold.
- A partial capture releases the rest of the hold.
- Money is a whole number of paise (`long`), never floating point.
- The domain also models refunds and provider reconciliation; the API does not expose them.

## Idempotency
`POST /api/payments` needs an `Idempotency-Key` header (1 to 128 characters, no spaces).

| Request | Result |
|---|---|
| First time | `201`, payment created |
| Same key, same request | The stored response, with `Idempotency-Replayed: true` |
| Same key, different request | `422` |

The payment and the key are saved in one transaction, and the database's primary key decides between
simultaneous requests. Only creation is covered; the other commands are protected by the payment's
state. The dashboard keeps the key while the form stays open, so closing it or refreshing the page
loses that protection. [Decision 0012](docs/decisions/0012-idempotent-payment-creation.md).

## The mock bank
`MockBank` runs inside the API. It approves `tok_approve`, declines `tok_decline`, holds no money and
never times out. **It is not a payment provider integration.** Because nothing happens outside the
database, each command saves in one transaction. A real provider cannot: its operation and our
transaction cannot commit together, so the attempt would be saved first and unknown outcomes
recovered. [Decision 0013](docs/decisions/0013-mock-bank.md).

## Double-entry ledger
Each movement of money is written as lines whose debits equal credits. Only capture moves money:

| Capture of ₹1,200 | Debit | Credit |
|---|---|---|
| Provider clearing (the provider owes us) | ₹1,200 | |
| Merchant payable (we owe the merchant) | | ₹1,200 |

The payment change and its posting are saved together. A deferred trigger refuses an unbalanced or
mismatched posting, a unique index allows one capture posting per payment, and the API's database
role cannot edit or delete ledger rows. [Decision 0014](docs/decisions/0014-capture-and-ledger.md).

## Run it locally
Needs the .NET 10 SDK, Node 24, Docker, PowerShell 7 and a free Supabase project for sign-in.
Full steps: [docs/setup-local.md](docs/setup-local.md).

    pwsh scripts/local-db.ps1                        # database, tables, permissions, settings
    dotnet run --project backend/src/PayCore.Api     # http://localhost:5007
    cd frontend && npm install && npm start          # http://localhost:4200

## API
All `/api` routes need a Supabase access token. Owner and Admin can change things; Viewer reads.

| Method and path | Does |
|---|---|
| `GET /api/me` | The caller's merchant and role |
| `POST /api/onboarding/merchant` | Creates the caller's merchant |
| `GET /api/dashboard/summary` | Counts and captured total |
| `GET /api/payments` | List, with `status`, `page`, `pageSize` |
| `POST /api/payments` | Create: `{ orderId, amount, currency: "INR" }` |
| `GET /api/payments/{id}` | Details and history |
| `POST /api/payments/{id}/authorize` | `{ cardToken: "tok_approve" \| "tok_decline" }` |
| `POST /api/payments/{id}/capture` | `{ amount }` in paise |
| `POST /api/payments/{id}/void` | Cancel the hold |
| `GET /api/payments/{id}/ledger` | The payment's postings |
| `GET /health`, `GET /health/ready` | Process up; database reachable (no token) |

`400` invalid input, `404` not yours or not there, `409` not allowed in this state or changed by
someone else, `422` reused key, `429` too many requests.

## Test
    dotnet test backend/PayCore.slnx                 # needs Docker (postgres:17-alpine)
    cd frontend && npm test -- --watch=false

## Security
See the [security review](docs/security-review.md) and [database schema](docs/database/schema.md).
Tenant isolation is enforced by the API's queries. Row level security keeps other database roles
out; it does not separate merchants.

## More
[Demo script](docs/demo-script.md) · [Deployment](docs/deployment.md) ·
[Future improvements](docs/future-improvements.md) · [Decisions](docs/decisions/) ·
[How it was built with Claude Code](docs/build-log.md)
