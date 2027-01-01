# P2 requirements

Given on 2026-12-30, before P2 started. Each branch must meet the parts that apply to it, with tests.
"How" is the planned design and may be refined when that branch is reviewed.

## Database permissions
| Table | API role may | How |
|---|---|---|
| Idempotency keys | select, insert, update | Only `Pending` to `Completed`; a completed record is never changed, enforced in the database |
| Simulator operations | select, insert, update | Updates follow the operation's lifecycle |
| Ledger | select, insert | No update or delete |
| Audit log | select, insert | No update or delete |

Migrations and grants must work on a new database and on one already set up
(see [decision 0011](decisions/0011-local-database-and-grants.md)).

## Recovery and idempotency
- **A provider operation never executes twice for one reference.** How: the simulator's table is
  unique by reference, and a repeat returns the stored result.
- **A crash between execution and saving the result is recoverable.** How: the attempt is saved as
  `Pending` before the call, and resending the same reference returns the original result.
- **Retrying a database transaction never posts to the ledger twice.** How: a unique key on
  merchant, kind and provider transaction id, in the same transaction as the state change.
- **The provider's answer is saved even if the browser disconnects.** How: the save after the call
  does not use the request's cancellation token.
- **Open, for `p2-idempotency`:** a key left `Pending` by a crash must be resumable. It cannot
  answer "still running" for ever.

## Authorization
- The payment stays `Created` while authorization is pending.
- The attempt and its unknown outcome are recorded separately.
- A timeout is never treated as a decline.

## Audit log
- Important command outcomes are recorded, in the same transaction as the state change they describe.
- It never holds passwords, tokens (test tokens included), connection strings or other secrets.

## Local development
- Application data is in Docker PostgreSQL. Sign-in still uses Supabase Auth.
- A development run must not use the Supabase database by accident.
