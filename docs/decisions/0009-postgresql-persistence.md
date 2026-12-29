# 0009: PostgreSQL through EF Core, mapping the domain directly

Date: 2026-12-29. Status: accepted. Replaces the in-memory store of 0006.

## Context
Payments must survive restarts, with all their history, without weakening the domain's rules.

## Options
- Supabase's REST data API, or Npgsql and EF Core from the API.
- Separate persistence classes with a mapper, or map the domain classes directly.
- Connect as the database owner, or as a limited role.

## Choice
- EF Core with Npgsql. Explicit mapping in `PayCoreDbContext`; the payment domain is unchanged.
  EF uses its private constructors and fields.
- The merchant link is a column the domain does not know about.
- Tables live in a private schema, with row level security and no policy for browser roles.
- The API uses `paycore_app`: read, insert, update. No delete and no schema changes.
- Migrations are applied by hand with the owner's connection.

## Trade-offs
- Loading does not re-run domain rules, so the database has its own check constraints.
- A separate persistence model would isolate the schema from domain renames, at the cost of a
  mapper and of new ways for the domain to be filled from outside.
- A new table needs its grant and policy added to `app-role.sql`.
- The schema uses PostgreSQL features, so the tests need a real PostgreSQL.
