# PayCore

A payment gateway API with a mock bank. It must keep money correct, traceable and verifiable, even with retried requests, partial failures, unreachable merchants and bank records that disagree with ours. Built to the standards of Razorpay and Stripe.

## How to work with me

- You write all the code. My goal is to understand every line and every decision, and to explain and defend them in an interview without notes. Help me understand everything; assume nothing.
- Use plan mode. Take one small step at a time and wait for my OK before moving on.
- Before each step, explain WHY we need it, what the alternatives are and why we pick this one, in simple terms. Explain C#, TypeScript and JavaScript basics in plain words when they come up.
- After writing code, walk me through each file: what it does, how data flows through it, and what would break if it were missing.
- For core payment logic (state transitions, idempotency, ledger postings, webhook signing), show me the edge cases first and the tests that prove them.
- After each step, ask me 2 interview-style questions. Do not move on until I explain the step back in my own words and you are satisfied. Correct me if I am wrong.

## Showcase files

Keep these current. They show the project was built with AI and is understood by me.

- `docs/decisions/` — one short ADR per major decision (context, options, choice, trade-offs).
- `docs/build-log.md` — per step: the prompt I gave, what you proposed, what I changed or pushed back on, and why.
- `docs/interview-notes.md` — the questions you asked and my final answers.
- Small commits with clear messages, one per step.

Record only what really happened. Never invent my pushback or write my answers for me.

## Goals

1. Payments move only through allowed states.
2. A retried request never creates a duplicate charge (idempotency keys).
3. Every money movement is recorded as balanced debits and credits (double-entry ledger).
4. Merchants get HMAC-signed webhooks through an outbox, with exponential backoff retries.
5. Daily settlement files are matched against the ledger and mismatches are reported.
6. Risky payments are scored: rule checks (velocity, amount spikes, card/IP country mismatch) feed Gemini, which returns a risk score and a plain-language decline reason.
7. Merchants see payments, refunds, webhooks and risk decisions in a dashboard.

Non-goals: no real bank or card network (a mock bank simulates approve, decline and timeout), and no real card numbers (test tokens only).

## Stack and layout

ASP.NET Core Web API on .NET 10 with minimal APIs, EF Core, PostgreSQL and Auth (Supabase), Angular dashboard, Gemini API. Hosting, free tiers only: Render (Docker), Vercel, Supabase. Public GitHub repo, with a README that explains design decisions.

- `backend/src/PayCore.Domain` — business rules. References no other project.
- `backend/src/PayCore.Infrastructure` — database, mock bank, Gemini.
- `backend/src/PayCore.Api` — HTTP endpoints and wiring.
- `backend/tests/PayCore.Domain.Tests` — xUnit.
- `frontend/` — Angular app.

## Commands

- Build: `dotnet build backend/PayCore.slnx`
- Test: `dotnet test backend/PayCore.slnx`
- Run the API: `dotnet run --project backend/src/PayCore.Api`
- Frontend (run inside `frontend/`): `npm start`, `npm run build`, `npm test`

## Domain rules

- Order: what the merchant wants to charge for. Payment: an attempt to take that money.
- States: `Created -> Authorized -> Captured`; `Authorized -> Voided`; `Created/Authorized -> Failed`; `Captured -> PartiallyRefunded -> Refunded`. A full refund may go straight from `Captured` to `Refunded`.
- Authorize holds funds. Capture takes them, once, in full or part. Refund returns captured money.
- Capture is two steps (start, then confirm or reject). An unused hold is released only when the provider confirms it (`ReleaseStatus`). Disputed capture reports block capture, void and fail until reconciled. See ADR 0005.
- A bank timeout is not a failure: the outcome is unknown, so the status does not change.
- Money is a `long` in the smallest currency unit plus a 3-letter currency code. Never `double` or `float`.

## Phases

1. Domain model, payment state machine, idempotency keys (current)
2. Double-entry ledger
3. Webhooks with outbox and retries
4. Angular merchant dashboard
5. AI risk scoring
6. Reconciliation of settlement files
7. Deployment and README

Phase 1, step 1 (solution and folder structure) is done. For the mock bank, a separate dummy server (`PayCore.MockBank`) plus an in-process fake for tests has been suggested, not yet decided. Step 2, the `Payment` state machine (`backend/src/PayCore.Domain/Payments/`), is done. PR3 (partial capture and authorization release, ADR 0005) is implemented on `feature/phase-1`; its two interview questions are answered. The step 2 questions are still open.

The read and create API, the Angular dashboard, Supabase sign-in, merchant isolation (ADR 0008) and PostgreSQL persistence (ADR 0009) are built. No money command is exposed; a route test enforces this. Every payment query must be scoped to the caller's merchant.
