# 0002: One repository, three backend projects

Date: 2026-12-25. Status: accepted.

## Context
The backend (ASP.NET Core) and dashboard (Angular) are deployed to different hosts. Money rules must stay correct and be easy to test.

## Options
- Two repositories, or one with `backend/` and `frontend/`.
- Backend as one project with folders, three projects, Clean Architecture with an Application layer, or vertical slices.

## Choice
One repository. Three projects: `Domain` (references nothing), `Infrastructure` (references `Domain`), `Api` (references both). Tests reference `Domain`.

## Trade-offs
- The compiler stops money rules from using the database or HTTP, and they can be tested without either.
- More files than a single project.
- There is no separate layer for use-case code yet. Revisit when endpoints grow.
- Each host has to be told which folder to build.
