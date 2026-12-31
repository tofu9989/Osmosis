# Osmosis

User management dashboard: Nuxt 4 + Pinia + Tailwind CSS 4 in front of an ASP.NET Core (.NET 10) API with JWT authentication.

```
backend/   ASP.NET Core minimal API, EF Core + SQLite, xUnit tests
frontend/  Nuxt app and server-side API proxy, Vitest tests
```

## Run locally

Requires the .NET 10 SDK and Node.js 22.22.3+, 24.15+ or 26+.

```powershell
# Terminal 1: API on http://localhost:5214
cd backend
dotnet run --project src/Osmosis.Api

# Terminal 2: web app on http://localhost:3000
cd frontend
npm install
npm run dev
```

On first start the API creates `admin@osmosis.local` and prints a generated password **once** in its console.
To choose the password yourself, run this in `backend` before the first start:

```powershell
dotnet user-secrets set "Seed:AdminPassword" "<password>" --project src/Osmosis.Api
```

Lost the password? Delete `backend/src/Osmosis.Api/osmosis.db` (this erases all local data) and start again.

In development the JWT key is random per start, so restarting the API signs everyone out. Set `Jwt:Key` the same way to keep sessions.

## Run with Docker and PostgreSQL

Copy `.env.example` to `.env`, fill in the secrets, then:

```powershell
docker compose up -d --build
```

The site is at http://localhost:3000. Only the web container is exposed; the API and database stay on the internal network. `docker compose down -v` also deletes the database.

## Test

```powershell
cd backend;  dotnet test
cd frontend; npm test; npm run typecheck
```

GitHub Actions runs the same checks plus a production build on every pull request and push to `main`.

## How authentication works

1. The login form posts to the Nuxt server, which forwards the credentials to the API.
2. The API returns a JWT. Nuxt stores it in an `HttpOnly` cookie, so page scripts can never read it.
3. Nuxt proxies `/api/**` and adds the token as a bearer header.

Every request also checks that the user is still active and the token has not been revoked. Changing a user's role, status or password, or deleting them, ends their sessions immediately. Changing your own password keeps the current session and ends the others.

## Roles and permissions

A role is a named set of permissions: `dashboard.view`, `users.view`, `users.manage` (includes `users.view`), `roles.manage` and `audit.view`. The built-in Admin role always has all of them and cannot be changed. Edits to a role apply on the next request, without signing in again.

Nobody can grant permissions they do not hold, or manage users and roles that hold them.

## Audit log

Sign-ins, failed sign-ins and every change to profiles, users and roles are recorded with who, when and from which IP address. Passwords are never recorded. Entries are kept indefinitely.

## API

| Endpoint | Access |
| --- | --- |
| `POST /api/auth/login` | Public, rate limited per IP |
| `GET`, `PUT /api/auth/me` | Signed in |
| `POST /api/auth/change-password` | Signed in, rate limited per IP |
| `GET /api/dashboard` | `dashboard.view` |
| `GET /api/users?search=&roleId=&isActive=&page=&pageSize=` | `users.view` |
| `GET /api/users/{id}` | `users.view` |
| `POST /api/users` and `PUT`, `DELETE /api/users/{id}` | `users.manage` |
| `GET /api/roles` | `users.view` or `roles.manage` |
| `POST /api/roles` and `PUT`, `DELETE /api/roles/{id}` | `roles.manage` |
| `GET /api/audit?search=&action=&from=&to=&page=&pageSize=` | `audit.view` |

## Production settings

| Variable | Purpose |
| --- | --- |
| `Jwt__Key` | Required signing secret, at least 32 characters |
| `Seed__AdminPassword` | Required on first start, to create the administrator |
| `Database__Provider` | `Sqlite` (default) or `Postgres` |
| `ConnectionStrings__Default` | Connection string for that database |
| `TrustedProxies__0`, `__1`, ... | Networks (CIDR) whose `X-Forwarded-For` is trusted, when Nuxt is on another host |
| `NUXT_API_BASE` | API URL as seen from the Nuxt server |

Serve the site over HTTPS: the session cookie is `Secure` in production. If Nuxt and the API run on different hosts, set `TrustedProxies` so login rate limiting and the audit log see real client IPs.

## Database changes

```powershell
cd backend
dotnet tool restore
dotnet ef migrations add <Name> --context AppDbContext --project src/Osmosis.Api -o Data/Migrations
dotnet ef migrations add <Name> --context PostgresDbContext --project src/Osmosis.Api -o Data/PostgresMigrations
```

SQLite and PostgreSQL each have their own migrations, so add both. They are applied when the API starts.

Tests use SQLite. To run them on PostgreSQL, set `TEST_POSTGRES` to a server connection string without a database name; CI runs both.
