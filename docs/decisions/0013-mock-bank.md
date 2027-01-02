# 0013: An in-process mock bank

Date: 2027-01-02. Status: accepted.

## Context
The MVP needs authorize and void without a real payment provider.

## Options
- A separate mock bank service called over HTTP, with timeouts and recovery.
- A simulation inside the API that answers at once.

## Choice
- `MockBank` approves `tok_approve` and declines `tok_decline`. Card numbers are refused.
- **It is a simulation, not a provider integration.** It holds no money and remembers nothing.
- Each command reads the payment, asks the bank and saves, in one database transaction.
- Void releases the hold and the mock confirms it in the same transaction.
- A command the state does not allow, or that loses a race, returns 409.

## Trade-offs
- **A real provider cannot work this way.** Its operation and our transaction cannot commit
  together: the attempt would have to be saved first, and unknown outcomes recovered.
- There is no timeout or unknown outcome to demonstrate.
- Of two simultaneous requests, both ask the mock and only one is saved. With a real bank that
  would place two holds.
- A repeated command gets 409, not the first response. Only payment creation replays.
