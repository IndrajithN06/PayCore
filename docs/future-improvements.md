# Future improvements

Left out of the MVP on purpose (2027-01-01), to finish a working demonstration first. None of this
is built.

## Needed before a real provider
A provider call and a database transaction cannot be committed together.
- Save an attempt before calling the provider, including for authorization.
- Timeouts and unknown outcomes: status queries, resending the same reference, recovery.
- Leases and fencing tokens, if recovery can run in more than one place.
- An append-only record of every provider report, and reconciliation of contradictory ones.
- Suspense and correction postings in the ledger.

## Idempotency
- "Check status" for a request with no answer, closing its key if nothing was created.
- Keeping the key across a page refresh.
- Lock and transaction timeouts, and a way to expire old keys.

## Product
- Orders, with one live payment per order.
- Audit log of who did what.
- Refunds and reversals, and multiple partial captures.
- Merchant webhooks, risk scoring, settlement file matching.
- One-click anonymous demo and deployment.

## Smaller gaps found in the MVP
- A message instead of a blank page when Supabase cannot be reached.
- A "waking the server" message for a sleeping free host.
- A database rule that every captured payment has a posting.
