# 0004: The payment guards its own state

Date: 2026-12-27. Status: accepted.

## Context
A payment changes over time, and some moves (capturing twice, refunding money never taken) would lose money.

## Options
- Boolean flags for each stage.
- A public status that each caller checks before setting.
- `Payment` with a private setter and one method per action.
- A state machine library such as Stateless.

## Choice
One method per action, `private set` on the state, plain C#. Each method checks the status, then the input, then changes. Amounts are stored as `long` paise; rupees are used only when showing or explaining them.

## Trade-offs
- Callers cannot skip the checks, and no library has to be learned.
- The allowed moves are spread across five methods, not listed in one table.
- It guards one in-memory copy only. Concurrent requests need a database concurrency check, and retries need idempotency keys.
