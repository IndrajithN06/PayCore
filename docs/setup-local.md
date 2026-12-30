# Running PayCore locally

Application data is in PostgreSQL on your machine. Sign-in uses your Supabase project.

## Once
1. Start Docker Desktop.
2. Configure sign-in: steps 1 to 4 of [setup-supabase.md](setup-supabase.md), then

        dotnet user-secrets set "Supabase:Url" "https://<project-ref>.supabase.co" --project backend/src/PayCore.Api

3. Copy `frontend/public/config.example.json` to `config.json` and fill it in.

## Set up the database
    pwsh scripts/local-db.ps1

It starts PostgreSQL on port 5433, applies migrations, creates the API's role, grants permissions
and saves the connection string in .NET user secrets. A remote connection string that was there is
kept as `ConnectionStrings:PayCoreSupabase`. **Run it again after pulling a new migration.**

## Run
    dotnet run --project backend/src/PayCore.Api      # http://localhost:5007
    cd frontend; npm start                            # http://localhost:4200

The database starts empty. Your Supabase sign-in works, and you create the merchant again.

## Stop, or start over
    docker compose stop          # keeps the data
    docker compose down -v       # deletes the local database

Keep `.env` while the database exists: it holds the passwords the database was created with.
