# Database schema

PostgreSQL, schema `paycore`, created by EF Core migrations. Money is `bigint` paise, times are
`timestamptz` in UTC, states are text.

| Table | Holds | Key and links |
|---|---|---|
| `merchants` | a business | `id` |
| `merchant_users` | who belongs to it, and their role | `id`; unique `supabase_user_id`; to `merchants` |
| `payments` | the payment's current state | `id`; `merchant_id` to `merchants` |
| `capture_attempts` | every capture instruction and report | (`payment_id`, `reference`) |
| `release_attempts` | every release instruction | (`payment_id`, `reference`) |
| `capture_lookups` | provider lookups that resolved a dispute | `id`; `payment_id` |
| `ledger_transactions` | one money movement; added only | `id`; unique (`payment_id`, `kind`); to `capture_attempts` |
| `ledger_entries` | its debit and credit lines; added only | (`transaction_id`, `line_number`) |
| `idempotency_keys` | the answer given for a key; written once | (`merchant_id`, `operation`, `key`) |

- **Order:** `sequence` keeps attempts as they were added; the domain reads "latest" from it.
- **Deletes:** every foreign key is `RESTRICT`. Nothing financial can be removed by accident.
- **Indexes:** (`merchant_id`, `created_at` desc, `id` desc), and the same with `status`.
- **Checks:** amount above 0; 0 <= captured <= authorized <= amount; refunded <= captured.
- **Concurrency:** PostgreSQL's `xmin`. A change to any attempt also updates the payment row.
- **Not stored:** calculated values such as released and outstanding amounts.
- Passwords are not stored. Supabase Auth keeps them; `supabase_user_id` is only a reference, with
  no foreign key into Supabase's own schema.
