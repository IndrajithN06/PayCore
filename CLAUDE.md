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

## Git workflow

- Never work on `main`. Each feature or logical unit gets its own branch, made from the latest `main` after fetching and checking it. Keep branches focused; do not split tiny changes that belong together.
- Never push or open a pull request until I have verified the change locally and said so.
- Before asking me to verify: run the backend and frontend tests and production builds that apply, check formatting and warnings, and review the whole diff for secrets, generated files and unrelated changes. Give me the exact commands to verify it, and explain the implementation and decisions.
- After I confirm: push the branch and open a pull request. CI must pass. Never merge without my explicit approval.
- After a merge, check that `main` is clean and in step with the remote before the next branch.
- Never force-push, delete branches or rewrite history without my approval.
- Report for each feature: branch, files changed, summary, tests and results, how to verify, Git status, and whether it is pushed or has a pull request.

## Goals

1. Payments move only through allowed states.
2. A retried request never creates a duplicate charge (idempotency keys).
3. Every money movement is recorded as balanced debits and credits (double-entry ledger).
4. Merchants get HMAC-signed webhooks through an outbox, with exponential backoff retries.
5. Daily settlement files are matched against the ledger and mismatches are reported.
6. Risky payments are scored by rule checks (velocity, amount spikes, card/IP country mismatch) and a model run in .NET. Gemini is optional wording only, off by default.
7. Merchants see payments, refunds, webhooks and risk decisions in a dashboard.

Non-goals: no real bank or card network (a mock bank simulates approve, decline and timeout), and no real card numbers (test tokens only).

## Stack and layout

ASP.NET Core Web API on .NET 10 with minimal APIs, EF Core, PostgreSQL and Auth (Supabase), Angular dashboard, optional Gemini API. Hosting, free tiers only: Render (Docker), Cloudflare Pages, Supabase. Local development keeps application data in Docker PostgreSQL. Public GitHub repo, with a README that explains design decisions.

- `backend/src/PayCore.Domain` — business rules. References no other project.
- `backend/src/PayCore.Infrastructure` — database, mock bank, Gemini.
- `backend/src/PayCore.Api` — HTTP endpoints and wiring.
- `backend/tests/PayCore.Domain.Tests` — xUnit.
- `backend/tests/PayCore.Api.Tests` — xUnit against a throwaway PostgreSQL in Docker.
- `frontend/` — Angular app.

## Commands

- Local database: `pwsh scripts/local-db.ps1` (again after a new migration). See `docs/setup-local.md`.
- Build: `dotnet build backend/PayCore.slnx`
- Format check: `dotnet format backend/PayCore.slnx --verify-no-changes`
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

The approved roadmap, decisions and P2 order are in `docs/roadmap.md`; P2 requirements are in `docs/p2-requirements.md`. Keep both current.

The current goal is a demonstrable MVP (see the top of `docs/roadmap.md`); do not add scope. Deferred work is listed in `docs/future-improvements.md`.

P1 is merged; its two interview questions are open, as are those of earlier steps (`docs/interview-notes.md`). P2 is in progress.

Built: the payment domain (including partial capture and release, ADR 0005), read and create API, Angular dashboard, Supabase sign-in, merchant isolation (ADR 0008), PostgreSQL persistence (ADR 0009). Authorize, capture and void run against an in-process mock bank (ADR 0013); a capture posts to the ledger (ADR 0014). A route test lists every endpoint. Every payment query must be scoped to the caller's merchant.
