# 0012: Idempotent payment creation

Date: 2027-01-01. Status: accepted.

## Context
A lost response or a double click could create the same payment twice.

## Options
- Remember keys in memory, or in the database.
- Check for the key and then insert, or let a unique constraint decide.
- A separate "in progress" state with leases, or one transaction.
- Store the response, or rebuild it on a retry.

## Choice
- `POST /api/payments` requires an `Idempotency-Key` of 1 to 128 characters.
- The payment and a record of the key, a hash of the request and the response text are inserted by
  one `SaveChangesAsync`, so both are saved or neither.
- The primary key (merchant, operation, key) decides between concurrent requests. The loser's
  transaction rolls back and it replays the winner's answer.
- A retry gets the stored text with `Idempotency-Replayed: true`. A different request with the same
  key gets 422.

## Trade-offs
- Only creation is covered. The other commands are protected by the payment's state rules.
- The dashboard keeps the key in memory. A page refresh loses it.
- Keys are never removed.
- A request that loses the race does its work before finding out.
- This works because creating a payment touches only our database. A call to an outside provider
  cannot be part of a database transaction and would need a different design.
