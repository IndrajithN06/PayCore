# 0003: Minimal APIs, grouped by feature

Date: 2026-12-25. Status: accepted.

## Context
ASP.NET Core offers two ways to define HTTP endpoints.

## Options
- **Controllers:** classes with attributes on their methods.
- **Minimal APIs:** functions mapped to routes.

## Choice
Minimal APIs, with each feature's routes in its own file.

## Trade-offs
Less ceremony, and Microsoft recommends them for new APIs. Controllers are common in existing codebases, and minimal APIs need our own discipline to stay organised.
