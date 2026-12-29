# PayCore

A payment gateway API (with a mock bank) that keeps money correct, traceable and verifiable.

Built with C# and .NET 10, covering authorization, capture, refunds and transaction management. Planned technologies include PostgreSQL, EF Core, Angular and Gemini AI.

## Layout

- `backend/` ASP.NET Core (.NET 10). Business rules live in `PayCore.Domain`, which depends on nothing.
- `frontend/` Angular merchant dashboard.

## Run

First set up a free Supabase project: [docs/setup-supabase.md](docs/setup-supabase.md). Then:

    dotnet run --project backend/src/PayCore.Api     # http://localhost:5007
    cd frontend && npm install && npm start          # http://localhost:4200

## Test

    dotnet test backend/PayCore.slnx                 # needs Docker (postgres:17-alpine)
    cd frontend && npm test -- --watch=false

## How it is secured

Supabase Auth checks passwords and issues tokens. The API verifies each token, finds the caller's
merchant in its own database and limits every query to it. See the decisions in `docs/decisions/`
and the [database schema](docs/database/schema.md).

`GET /health` says the API is running; `GET /health/ready` says it can reach the database.
See the [security review](docs/security-review.md).

## Not built yet

Idempotency keys, a real or mock bank, refunds and reversals as described in the decisions, ledger,
webhooks, settlement reconciliation, inviting more users and deployment.
