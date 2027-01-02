# Deployment report

Written 2027-01-02, updated 2027-01-03. **Nothing has been deployed.** Free-tier terms change: check them again on the
day, and stop if any service asks for a card or a paid plan.

## Readiness: not ready yet
| Check | Result |
|---|---|
| Release publish of the API | Works |
| API started in Production mode against local PostgreSQL | `/health` and `/health/ready` 200, `/api/me` 401, unknown Host 400 |
| Frontend production build | Works |
| Secrets in tracked files or history | None found |
| Known vulnerable packages (NuGet, npm) | None on this date |
| Dockerfile and hosting files | **Not in the repository; the ones below are untested** |
| MVP branches merged, with CI passing | Done |
| Browser test of the whole flow | Passed locally with a stand-in for sign-in; real Supabase sign-in checked separately |
| Sign-in for visitors | **Not solved** (see blockers) |

## Recommended free architecture
```
Browser ─▶ Vercel (Angular files; /api/* rewritten) ─▶ Render (API, Docker) ─▶ Supabase PostgreSQL
   └──────────────────────── sign in ───────────────────────────────────────▶ Supabase Auth
```
The rewrite keeps the browser on one origin, so **no CORS and no code change** are needed.

| Service | Free-tier facts to know |
|---|---|
| Vercel Hobby | Personal, non-commercial use only; external rewrites time out after 120 s ([plan](https://vercel.com/docs/plans/hobby), [rewrites](https://vercel.com/docs/routing/rewrites)) |
| Render free web service | Sleeps after 15 idle minutes, about a minute to wake; 750 instance hours a month ([overview](https://render.com/blog/free-tier)). Some users report being asked for a card |
| Supabase Free | A quiet project may pause after about a week; built-in email reaches only your team ([pausing](https://supabase.com/kb/faqs/platform/free-project-pausing), [email](https://supabase.com/docs/guides/auth/auth-smtp)) |

Alternative: Cloudflare Pages for the frontend, as the earlier roadmap said. It needs CORS and an
API address in the app, which is new code.

## Environment variables
**Render (API)**
| Name | Value |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ASPNETCORE_HTTP_PORTS` | `10000` |
| `Supabase__Url` | `https://<project-ref>.supabase.co` |
| `ConnectionStrings__PayCore` (secret) | Session pooler, user `paycore_app.<project-ref>`, `SSL Mode=Require;Maximum Pool Size=10` |
| `AllowedHosts` | `<api>.onrender.com` |
| `ForwardedHeaders__Enabled` | `true` |

Optional: `Supabase__Audience`, `RateLimits__Reads`, `RateLimits__Writes`, `RateLimits__Anonymous`.
**Never set** `PAYCORE_MIGRATIONS_CONNECTION` or `Database__AllowRemoteInDevelopment` on the host.

**Vercel (build)**: `SUPABASE_URL`, `SUPABASE_PUBLISHABLE_KEY` (the publishable key only).

## Files to add first
`backend/Dockerfile`
```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/PayCore.Api/PayCore.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "PayCore.Api.dll"]
```
`backend/.dockerignore`
```
**/bin
**/obj
```
`frontend/vercel.json`
```json
{
  "rewrites": [
    { "source": "/api/:path*", "destination": "https://<api>.onrender.com/api/:path*" },
    { "source": "/(.*)", "destination": "/index.html" }
  ],
  "headers": [
    {
      "source": "/(.*)",
      "headers": [
        {
          "key": "Content-Security-Policy",
          "value": "default-src 'self'; connect-src 'self' https://<project-ref>.supabase.co; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'"
        },
        { "key": "X-Content-Type-Options", "value": "nosniff" },
        { "key": "Referrer-Policy", "value": "no-referrer" }
      ]
    }
  ]
}
```
The content policy must be checked in the browser console; a build step that inlines scripts or
event handlers would be blocked by it.

## Steps
1. Start from `main`, with CI passing.
2. Add the files above on a branch. Test the image locally: `docker build backend`.
3. **Database first.** In Supabase's SQL editor, run `docs/database/app-role.sql` only if the
   `paycore_app` role does not exist yet. Then, from your machine:

       cd backend
       $env:PAYCORE_MIGRATIONS_CONNECTION = "<owner connection, session pooler>"
       dotnet ef database update --project src/PayCore.Infrastructure --startup-project src/PayCore.Infrastructure
       Remove-Item Env:PAYCORE_MIGRATIONS_CONNECTION

   Then run `docs/database/app-grants.sql` in the SQL editor. The new tables need it.
4. **Render:** new Web Service from the repository, branch `main`, root directory `backend`, Docker,
   free instance, the region closest to your database, health check path `/health`, the variables
   above.
5. **Vercel:** import the repository, root directory `frontend`, output directory
   `dist/PayCore/browser`, Node 24, and this build command:

       node -e "require('fs').writeFileSync('public/config.json',JSON.stringify({supabaseUrl:process.env.SUPABASE_URL,supabasePublishableKey:process.env.SUPABASE_PUBLISHABLE_KEY}))" && npm run build

6. **Supabase Auth:** set the Site URL to the Vercel address and add it, with `/**`, to the redirect
   URLs. Keep email confirmation on and the Data API closed to `paycore`.
7. **Verify:** `/health` and `/health/ready` on Render; `/api/me` without a token returns 401
   through the Vercel address; a deep link reloads; sign in; run the [demo script](demo-script.md).
8. Check that Render sees the expected host: if health checks return 400, `AllowedHosts` is wrong.

**Rollback:** redeploy the previous commit. The new migrations only add tables.

## Blockers
1. The full money flow has not been run with a real Supabase sign-in.
2. The hosting files are untested.
3. The Supabase database does not yet have the new tables or grants.
4. **Visitors cannot register:** confirmation email reaches only your team. Choose one: a demo
   account you create in the Supabase dashboard and share on request (it can create data, all
   simulated), your own SMTP provider, or a recorded walkthrough.

## Known limits when hosted
- Behind two proxies, callers without a token share one rate limit; signed-in users do not.
- Rate limits reset on restart.
- The first request after a sleep is slow, and the dashboard shows no special message for it.
