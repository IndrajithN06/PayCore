# PayCore

A payment gateway API (with a mock bank) that keeps money correct, traceable and verifiable.

Built with C# and .NET 10, EF Core, PostgreSQL, Angular and Supabase Auth. It is a learning project with a simulated provider: no real money moves. The plan is in [docs/roadmap.md](docs/roadmap.md).

## Layout

- `backend/` ASP.NET Core (.NET 10). Business rules live in `PayCore.Domain`, which depends on nothing.
- `frontend/` Angular merchant dashboard.

## Run

Set up sign-in and the local database first: [docs/setup-local.md](docs/setup-local.md). Then:

    pwsh scripts/local-db.ps1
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

## Retries
Creating a payment needs an `Idempotency-Key` header. Sending the same request again returns the
first answer and creates nothing ([decision 0012](docs/decisions/0012-idempotent-payment-creation.md)).

## The bank is a simulation
Authorize and void use `MockBank`, which runs inside the API, approves or declines a test token and
holds no money. It is not a provider integration, and a real one could not be saved in one
transaction like this ([decision 0013](docs/decisions/0013-mock-bank.md)).

## Money and the ledger
A capture takes all or part of the hold once, releases the rest and posts balanced debit and credit
lines in the same transaction. The database refuses a posting that does not balance
([decision 0014](docs/decisions/0014-capture-and-ledger.md)).

## Not built yet

Refunds over the API, orders, webhooks, risk scoring, settlement matching, inviting more users and
deployment. The payment domain already models capture and release, but nothing calls it yet.
