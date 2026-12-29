# 0010: API hardening and continuous integration

Date: 2026-12-30. Status: accepted.

## Context
The API will be public on a small free server.

## Options
- Rate limiting: ASP.NET's built-in limiter, a gateway in front, or a shared store such as Redis.
- Proxy headers: trust them always, never, or when a setting says a proxy is there.
- Health: one check including the database, or separate liveness and readiness.

## Choice
- The built-in limiter, in memory, keyed by the verified user id, or the address without one.
- Proxy headers are used only with `ForwardedHeaders:Enabled`, and only the last entry.
- `/health` answers if the process runs; `/health/ready` also reads the database.
- GitHub Actions builds and tests on pull requests and `main`, with actions pinned to commits.

## Trade-offs
- Counts are lost on restart and would not be shared between instances. Redis would cost money.
- A wrong proxy setting either lets callers fake their address or groups everyone together.
- A paused database does not make the host restart the app, which would not help.
- Pinned actions must be updated by hand.
