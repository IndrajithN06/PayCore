# 0006: Read API over an in-memory store

Date: 2026-12-28. Status: accepted. The in-memory store and startup sample data were replaced by 0009.

## Context
The dashboard needs payments to read before there is a database. Money commands are not safe to expose yet.

## Options
- Wait for EF Core and PostgreSQL, or start with an in-memory store behind an interface.
- Put the store interface and use cases in a new Application project, or in the existing projects.
- Return domain objects, or map them to response records.

## Choice
- Only `GET /api/payments` and `GET /api/payments/{id}`.
- `IPaymentStore` and its in-memory implementation live in `Infrastructure`; `PaymentService` lives in `Api`.
- `Payment` is mapped to DTOs and never serialized.
- Lists are newest first, then by id.
- Sample data, built through domain methods, only in Development.

## Trade-offs
- The service depends on an interface owned by `Infrastructure`. A simplification for this project; an Application project may be added if it grows.
- Data is lost on restart, and listing reads every payment into memory.
- No per-payment locking yet. The first command endpoint must add it, and must not hold it while calling a provider.
- No authentication: local use only.
- A test fails if any route is added, so new endpoints are a deliberate change.
