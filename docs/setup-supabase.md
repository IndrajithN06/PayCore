# Setting up Supabase for PayCore

For local development you need only steps 1 to 4: the database runs on your machine
(see [setup-local.md](setup-local.md)). Steps 5 onwards prepare a Supabase database for deployment.

Run commands from the repository root unless a step says otherwise. Never commit the values.

## 1. Create the project
Create a free project at supabase.com. Save the database password it asks for.

## 2. Check the signing keys
Project Settings, **JWT Keys**. The current key must be asymmetric (**ES256** or RS256).
If it is the legacy HS256 secret, migrate to signing keys first: PayCore checks tokens against the
project's published public keys and rejects shared-secret tokens.

## 3. Sign-in settings
Authentication, **URL Configuration**: set the Site URL to `http://localhost:4200` and add
`http://localhost:4200/**` to the redirect URLs. Email confirmation is your choice; the app
handles both.

## 4. Copy the values
- Project URL: `https://<project-ref>.supabase.co`
- **Publishable** key (`sb_publishable_...`), under API Keys. Never use a secret key.
- The **session pooler** connection details from the **Connect** button (port 5432). The direct
  connection needs IPv6, which many free hosts do not have. Do not use the transaction pooler.

## 5. Create the tables
In PowerShell, with the database owner's password:

```powershell
cd backend
dotnet tool restore
$env:PAYCORE_MIGRATIONS_CONNECTION = "Host=<pooler-host>;Port=5432;Database=postgres;Username=postgres.<project-ref>;Password=<database-password>;SSL Mode=Require"
dotnet ef database update --project src/PayCore.Infrastructure --startup-project src/PayCore.Infrastructure
Remove-Item Env:PAYCORE_MIGRATIONS_CONNECTION
```

This only creates the `paycore` schema. It drops nothing.

## 6. Create the API's database role
Open `docs/database/app-role.sql`, copy it into the Supabase **SQL editor**, replace `CHANGE_ME`
with a long random password there, and run it once. Do not save the password into the file. Then
run `docs/database/app-grants.sql` there too, and **again after every migration**.

## 7. Configure the API
In Development the API refuses a remote database unless `Database:AllowRemoteInDevelopment` is `true`.

```powershell
dotnet user-secrets set "Supabase:Url" "https://<project-ref>.supabase.co" --project backend/src/PayCore.Api
dotnet user-secrets set "ConnectionStrings:PayCore" "Host=<pooler-host>;Port=5432;Database=postgres;Username=paycore_app.<project-ref>;Password=<app-role-password>;SSL Mode=Require;Maximum Pool Size=10" --project backend/src/PayCore.Api
```

User secrets live outside the repository and are read only in Development.

## 8. Configure Angular
Copy `frontend/public/config.example.json` to `frontend/public/config.json` and fill in the
project URL and publishable key. Git ignores `config.json`.

## 9. Run

```powershell
dotnet run --project backend/src/PayCore.Api      # http://localhost:5007
cd frontend; npm install; npm start               # http://localhost:4200
```

## 10. Check the Data API cannot see the tables
Project Settings, **Data API**: `paycore` must not be in the exposed schemas. Leave it that way.

## Sample payments (Development only)
Register a separate account, **do not complete onboarding**, copy its user ID from
Authentication, Users, and run:

```powershell
dotnet run --project backend/src/PayCore.Api -- seed-sample-data <user-id>
```

It creates "Development Sample Merchant" with 12 payments, owned by that account only.
Running it again adds nothing.

## Tests
`dotnet test backend/PayCore.slnx` needs Docker running and the `postgres:17-alpine` image. It
uses a throwaway container and never your Supabase database.

## Notes for free hosting later
- Set the same settings as environment variables (`.env.example`).
- Serve the dashboard and forward `/api` to the API from the same origin (a rewrite), which avoids
  CORS. No CORS policy is configured.
- Generate `config.json` when the dashboard is built.
- Run migrations by hand from your machine, not when the API starts.
- Free services sleep or pause when idle; check the current limits of each one.
