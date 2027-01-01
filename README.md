# Osmosis

User management dashboard: Nuxt 4 + Pinia + Tailwind CSS 4 in front of an ASP.NET Core (.NET 10) API with JWT authentication.

```
backend/   ASP.NET Core minimal API, EF Core + SQLite/PostgreSQL, xUnit tests
frontend/  Nuxt app and server-side API proxy, Vitest tests
```

## Features

- Users, roles and permissions, departments with a head and members.
- Profile page, audit log, dashboard charts of sign-ins and new users.
- Invite users and reset passwords by email, import and export users as CSV.
- Two-factor sign-in with an authenticator app and single-use recovery codes.
- Tasks with due dates, status and a visible-to-you list for everyone.
- Leave and expense approvals, decided in one step by the department head.
- Inventory with products, stock movements and full stock history.
- Thai and English interface, light and dark theme.

## Run locally

Requires the .NET 10 SDK and Node.js 22.22.3+, 24.15+ or 26+.

Before the first start, choose the administrator's password:

```powershell
cd backend
dotnet user-secrets set "Seed:AdminPassword" "<password>" --project src/Osmosis.Api
```

Then start both parts:

```powershell
# Terminal 1: API on http://localhost:5214
cd backend
dotnet run --project src/Osmosis.Api

# Terminal 2: web app on http://localhost:3000
cd frontend
npm install
npm run dev
```

On first start the API creates `admin@osmosis.local` with that password. Later changes to the setting do not affect the account.

Lost the password? Delete `backend/src/Osmosis.Api/osmosis.db` (this erases all local data) and start again.

In development the JWT key is random per start, so restarting the API signs everyone out. Set `Jwt:Key` the same way to keep sessions.

In development, outgoing email (invitations and password resets) is written as `.eml` files to `backend/src/Osmosis.Api/mail/` instead of being sent, so you can open the links from there.

## Run with Docker and PostgreSQL

Copy `.env.example` to `.env`, fill in the secrets, then:

```powershell
docker compose up -d --build
```

The site is at http://localhost:3000. Only the web container is exposed; the API and database stay on the internal network. `docker compose down -v` also deletes the database.

Compose also starts Mailpit at http://localhost:8025, which catches all outgoing email instead of sending it. Set `SMTP_HOST` and the other `SMTP_*` values in `.env` to use a real mail server, which must support TLS.

## Test

```powershell
cd backend;  dotnet test
cd frontend; npm test; npm run typecheck
```

GitHub Actions runs the same checks plus a production build on every pull request and push to `main`.

## How authentication works

1. The login form posts to the Nuxt server, which forwards the credentials to the API.
2. The API returns a JWT. Nuxt stores it in an `HttpOnly` cookie, so page scripts can never read it.
3. Nuxt proxies `/api/**` and adds the token as a bearer header. It refuses changes submitted from other sites.

Every request also checks that the user is still active and the token has not been revoked. Changing a user's role, status or password, or deleting them, ends their sessions immediately. Changing your own password keeps the current session and ends the others.

## Two-factor sign-in

Two-factor sign-in is opt-in for each user from the profile page. Enabling it shows a QR code for an authenticator app, then ten single-use recovery codes. Turning it off needs the password and a code from the app or a recovery code. After five wrong codes the account is locked for 15 minutes. An administrator can reset two-factor for a user, which also signs that user out.

The TOTP secret is stored in the database **unencrypted**, so protect database backups accordingly.

## Roles and permissions

A role is a named set of permissions: `dashboard.view`, `users.view`, `users.manage` (includes `users.view`), `roles.manage`, `departments.manage`, `tasks.manage`, `approvals.manage`, `inventory.view`, `inventory.manage` (includes `inventory.view`) and `audit.view`. The built-in Admin role always has all of them and cannot be changed. Edits to a role apply on the next request, without signing in again.

Nobody can grant permissions they do not hold, or manage users and roles that hold them. Because department heads decide approvals, choosing a head or managing a head's account also requires `approvals.manage`. So does adding other people to a department you head.

- Anyone signed in can see tasks they created or were assigned, add tasks for themselves and change their status. `tasks.manage` sees all tasks and can assign tasks to other people and edit or delete any task.
- Anyone signed in can request leave or an expense. The head of the requester's current department, or anyone with `approvals.manage`, can approve or reject it, but never their own request. Requesters can cancel while a request is pending.
- `inventory.view` sees products and stock history; `inventory.manage` adds, edits and deletes products and records stock movements.

## Email

Invitations and password-reset links are emailed in the background using the `App:PublicUrl` address and the `Email` settings. Invitation links last 7 days; reset links last 1 hour.

Emails are queued in memory: a restart drops any pending message, and failed sends are not retried. In development the queue writes `.eml` files; in Docker Compose it sends to Mailpit.

## Modules

- **Departments** group users and pick one head. A department head is the first approver for requests from its members.
- **Tasks** are visible to their creator and assignee, sorted with overdue and unfinished work first. Status values are `todo`, `inProgress` and `done`.
- **Approvals** are leave (start and end date) or expense (amount in THB) requests. A request stores the requester and reviewer names so the record stays readable after an account is deleted.
- **Inventory** keeps one warehouse. Each stock movement records the balance after it, and stock can never go negative. A product with movement history cannot be deleted. Low stock means quantity at or below the product's minimum.

## Audit log

Sign-ins, failed sign-ins and every change to profiles, two-factor settings, users, roles, departments, tasks, approvals and inventory are recorded with who, when and from which IP address. Stock movements are also kept in each product's stock history, with the name and email of whoever recorded them. Passwords are never recorded. Entries are kept indefinitely.

## API

| Endpoint | Access |
| --- | --- |
| `POST /api/auth/login` | Public, rate limited per IP |
| `POST /api/auth/forgot-password`, `/reset-password` | Public, rate limited per IP |
| `GET`, `PUT /api/auth/me`, `POST /api/auth/change-password` | Signed in |
| `/api/auth/two-factor/setup`, `/enable`, `/disable` | Signed in |
| `GET /api/dashboard` | `dashboard.view` |
| `GET /api/users?search=&roleId=&isActive=&page=&pageSize=` | `users.view` |
| `GET /api/users/{id}` | `users.view` |
| `POST /api/users` and `PUT`, `DELETE /api/users/{id}` | `users.manage` |
| `POST /api/users/{id}/invite`, `/reset-two-factor` | `users.manage` |
| `GET /api/users/export`, `POST /api/users/import` | `users.view` / `users.manage` |
| `GET /api/roles` | `users.view` or `roles.manage` |
| `POST /api/roles` and `PUT`, `DELETE /api/roles/{id}` | `roles.manage` |
| `GET /api/departments`, `GET /api/people` | Signed in |
| `POST /api/departments` and `PUT`, `DELETE /api/departments/{id}` | `departments.manage` |
| `/api/tasks` and `/api/tasks/{id}` | Signed in, with ownership rules |
| `/api/approvals`, `/summary`, `/{id}/decision`, `/{id}/cancel` | Signed in, with reviewer rules |
| `GET /api/products`, `/{id}`, `/{id}/movements` | `inventory.view` |
| `POST /api/products` and `PUT`, `DELETE /api/products/{id}` | `inventory.manage` |
| `POST /api/products/{id}/movements` | `inventory.manage` |
| `GET /api/audit?search=&action=&from=&to=&page=&pageSize=` | `audit.view` |

## Production settings

| Variable | Purpose |
| --- | --- |
| `Jwt__Key` | Required signing secret, at least 32 characters |
| `Seed__AdminPassword` | Required on first start, to create the administrator |
| `Database__Provider` | `Sqlite` (default) or `Postgres` |
| `ConnectionStrings__Default` | Connection string for that database |
| `App__PublicUrl` | Address people use to open the app; used in emailed links |
| `App__TimeZone` | Time zone for today's date and audit times (default `Asia/Bangkok`) |
| `Email__Host`, `Email__Port`, `Email__Security`, `Email__User`, `Email__Password`, `Email__From` | SMTP server for invitations and password resets; `Security` is `StartTls` (default) or `SslOnConnect` |
| `Email__PlaintextHost` | The one SMTP server that may be used without encryption, such as an internal relay; the API will not start with any other unencrypted server |
| `Email__PickupDirectory` | Write `.eml` files here instead of sending; development uses `mail` |
| `RateLimiting__LoginPermitsPerMinute` | Login and password-endpoint requests allowed per IP per minute (default 10) |
| `TrustedProxies__0`, `__1`, ... | Networks (CIDR) whose `X-Forwarded-For` is trusted, when Nuxt is on another host |
| `NUXT_API_BASE` | API URL as seen from the Nuxt server |

Serve the site over HTTPS: the session cookie is `Secure` in production, and browsers that have visited over HTTPS refuse plain HTTP on that domain for a year (HSTS). Production pages also send a Content Security Policy that blocks scripts, styles and images from other sites; to load one, add its address in `frontend/server/plugins/content-security-policy.ts`. A reverse proxy must keep the original `Host` header, or older browsers cannot sign in. If Nuxt and the API run on different hosts, set `TrustedProxies` so login rate limiting and the audit log see real client IPs.

## Database changes

```powershell
cd backend
dotnet tool restore
dotnet ef migrations add <Name> --context AppDbContext --project src/Osmosis.Api -o Data/Migrations
dotnet ef migrations add <Name> --context PostgresDbContext --project src/Osmosis.Api -o Data/PostgresMigrations
```

SQLite and PostgreSQL each have their own migrations, so add both. They are applied when the API starts.

Tests use SQLite. To run them on PostgreSQL, set `TEST_POSTGRES` to a server connection string without a database name; CI runs both.
