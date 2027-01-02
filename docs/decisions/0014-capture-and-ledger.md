# 0014: Capture with a double-entry ledger

Date: 2027-01-02. Status: accepted.

## Context
Capture is the first command that moves money, so it needs a record that cannot drift from the
payment.

## Options
- A balance column, or a ledger of entries that are only added.
- Check balance in C# only, with a `CHECK` constraint, or with a trigger at commit.
- Post in the same transaction as the payment, or afterwards.

## Choice
- A ledger header and its lines. A capture debits provider clearing and credits merchant payable.
- The payment change, the release of the unused hold and the posting are saved by one
  `SaveChangesAsync`.
- A deferred trigger refuses, at commit, a posting whose debits and credits do not both equal its
  amount, or that does not match the payment's captured amount, currency and merchant.
- A unique index allows one capture posting per payment.
- The API role can only read and add ledger rows.

## Trade-offs
- The database checks that each posting is sound. It does not force every captured payment to have
  one; the only capture path does that, and tests cover it.
- The database owner can bypass all of it.
- The mock bank accepts every capture the payment's rules allow. There is no capture decline or
  timeout.
- A repeated capture gets 409, not the first response.
- Refunds, which would post the opposite entry, are not built.
