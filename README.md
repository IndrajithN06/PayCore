# PayCore

A payment gateway API (with a mock bank) that keeps money correct, traceable and verifiable.

## Layout

- `backend/` ASP.NET Core (.NET 10). Business rules live in `PayCore.Domain`, which depends on nothing.
- `frontend/` Angular merchant dashboard.

## Run

    dotnet test backend/PayCore.slnx
    cd frontend && npm start
