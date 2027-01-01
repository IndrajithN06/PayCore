# Roadmap

Revision 2, approved 2026-12-30, with the changes made since. **The MVP below is the current plan**;
the rest of this file is kept for after it.

## MVP (2027-01-01)
A demonstrable version: sign-in and merchant isolation, create and read payments, idempotent
creation, authorize, capture and void against an in-process **simulated** bank that approves or
declines, and a balanced double-entry ledger. Orders, the audit log and everything in
[future-improvements.md](future-improvements.md) are deferred.

1. `p2-idempotency`
2. `mvp-authorize-void`
3. `mvp-capture-ledger`
4. `mvp-demo`

## Phases
| Phase | Content | State |
|---|---|---|
| P1 | CI, security review, rate limiting, headers, health check | Merged. Two interview questions still open |
| P2 | Orders, idempotency, concurrency, provider simulator, authorize, capture, void, failure, ledger, audit log | In progress |
| P3 | Signed provider events, event inbox, lookup, reconciliation | Not started |
| P4 | Refunds and reversals | Not started |
| P5 | Risk rules, then a model trained in Python on synthetic data and run in .NET with ONNX. Gemini is optional wording only, off by default | Not started |
| P6 | Merchant webhooks and API documentation | Not started |

## Deployment
Changed 2026-12-30: no full deployment yet. Build and test locally, keep CI passing, run an early
deployment smoke test once the core payment work is ready, and deploy fully after the major phases.
The one-click anonymous demo moves next to that early deployment (decision D1).

Hosting stays free: Angular on Cloudflare Pages, the API on Render, Supabase for Auth and the
deployed database. No paid plan, trial or card without asking first.

## Approved decisions
1. Visitors from outside get demo access only. Email registration and confirmation are unchanged.
2. A demo lasts 24 hours, with at most 50 payment attempts.
3. Posted ledger entries are immutable. Only expired demo data is removed, by a narrow database function.
4. Demo records are cleaned up on demand; abandoned Auth users by hand at first.
5. Contradictory provider reports go to manual review. No correction is posted automatically.
6. Capture and refund code may be reworked around provider event and transaction ids. Explain changed tests.
7. Development and testing use local Docker PostgreSQL.
8. Gemini is off by default, and the application works without it.
9. P6 is webhooks and API documentation. API keys and CSV reports are deferred.
10. Ledger balance is enforced in the database at commit, not by a `CHECK` constraint.
11. Anonymous users reach demo endpoints only. Tenant isolation and token checks are not weakened.

P2 decisions, approved 2026-12-30:
- **D1** The anonymous demo is built next to the early deployment, not now.
- **D2** `Authorize` becomes start, confirm and reject. Some existing tests change.
- **D3** An append-only audit log is added.
- **D4** An order has at most one live payment. A new one is allowed after `Failed` or `Voided`.
- **D5** The provider simulator keeps its own table.

## P2 order
One branch and pull request each, with its own Angular part.

1. `p2-prep`: local database, permissions, records
2. `p2-idempotency`: idempotency on creating a payment
3. `p2-orders`
4. `p2-authorization-attempts`: domain only
5. `p2-authorize`: simulator, authorize, decline, timeout
6. `p2-ledger`
7. `p2-capture`
8. `p2-void`: void and release retry

The requirements for these are in [p2-requirements.md](p2-requirements.md).

## Not yet decided
- **Settlement-file matching** was a goal in the first problem statement (match daily files against
  the ledger and report mismatches). Revision 2 does not include it. It needs a place or an explicit drop.
