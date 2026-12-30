# 0011: A local development database, and re-runnable grants

Date: 2026-12-30. Status: accepted. Changes how 0009's database role is set up.

## Context
P2 adds tables. Trying migrations on the Supabase database is risky, and the one script that created
the API's role and its permissions could only run once, so new tables had no way to be granted on an
existing database.

## Options
- Local database: PostgreSQL installed on Windows, or a Docker container.
- Grants: inside each migration, or in one script that can be run again.
- Against using Supabase by accident: rely on changing a setting, or have the API refuse.

## Choice
- `compose.yaml` runs PostgreSQL 17 on `127.0.0.1:5433`, set up by `scripts/local-db.ps1`.
  Passwords are generated into `.env`, which Git ignores.
- `app-role.sql` creates the login once. `app-grants.sql` removes all table permissions and grants
  exactly what it lists, in one transaction, after every migration.
- In Development the API refuses a database that is not on this machine, unless
  `Database:AllowRemoteInDevelopment` is true.

## Trade-offs
- Docker must be running.
- A migration and the grants are two steps. On a hosted database, forgetting the second gives
  "permission denied"; a test makes sure each table is listed.
- Grants in a migration would be skipped wherever the role did not exist yet, so they are not there.
- A tunnel or proxy on `localhost` would pass the guard. It prevents accidents, not intent.
