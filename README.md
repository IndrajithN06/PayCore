# PayCore

A payment gateway API (with a mock bank) that keeps money correct, traceable and verifiable.

Built with C# and .NET 10, covering authorization, capture, refunds and transaction management. Planned technologies include PostgreSQL, EF Core, Angular and Gemini AI.

## Layout

- `backend/` ASP.NET Core (.NET 10). Business rules live in `PayCore.Domain`, which depends on nothing.
- `frontend/` Angular merchant dashboard.

## Run

    dotnet test backend/PayCore.slnx
    cd frontend && npm start
