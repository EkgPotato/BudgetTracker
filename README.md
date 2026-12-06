# Podlicz

Podlicz is a personal and household budgeting application. The backend projects use the `Finance.*` namespace family.

## Architecture

- `src/Finance.Domain` — domain entities, enums, and business rules with no EF Core or ASP.NET Core dependencies.
- `src/Finance.Infrastructure` — EF Core persistence, ASP.NET Core Identity, model configuration, and database migrations.
- `src/Finance.Api/Features` — MVC endpoints, contracts, and services grouped by accounts, auth, budget spaces, categories, reports, transactions, and transfers.
- `src/Finance.Localization` — localized API response and validation-message resources.
- `frontend` — Vue 3 single-page application.
- `tests/Finance.Tests` — automated unit and integration tests.

Controllers handle HTTP concerns, feature services coordinate use cases and queries, and request DTOs validate financial inputs. The API returns Problem Details for HTTP errors and includes a stable `code` for recognized business errors.

The frontend groups pages, routes, and state by domain under `frontend/src/features`. App wiring lives in `frontend/src/app`, and reusable UI, utilities, and theme tokens live in `frontend/src/shared`. The layout follows the [Vue School feature-based architecture guide](https://vueschool.io/articles/vuejs-tutorials/how-to-structure-a-large-scale-vue-js-application/).

## Prerequisites

- .NET SDK 10
- Node.js 24 or later
- Docker Desktop, recommended for SQL Server and Mailpit

## Local development

1. Configure local API secrets. Do not commit them to source control:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:FinanceDb" "Server=localhost,1433;Database=Finance;User Id=sa;Password=<your-password>;TrustServerCertificate=True;Encrypt=False" --project src/Finance.Api
   ```

2. Copy `.env.example` to `.env`, set the corresponding local values, and start the dependencies:

   ```powershell
   docker compose up -d sqlserver mailpit
   ```

3. Trust the development certificate:

   ```powershell
   dotnet dev-certs https --trust
   ```

4. Start the API with the **Debug (HTTPS)** profile (`https://localhost:7180`) and start the frontend:

   ```powershell
   npm run dev --prefix frontend
   ```

## Docker

1. Copy `.env.example` to `.env` and replace every placeholder with a unique secret.
2. Start the application:

   ```powershell
   docker compose up --build
   ```

The frontend is available at `http://localhost:5173`, the API at `http://localhost:5180`, and Mailpit at `http://localhost:8025`.

For HTTPS in Docker, generate a development certificate and use the configuration in `docker-compose.https.yml`.

## Production on a VPS

Use the standalone `docker-compose.production.yml` on a Linux VPS with Docker Compose. Point the domain's DNS records at the VPS and make TCP 80 and 443 reachable for Caddy. Keep frontend and API on this same HTTPS origin. SQL Server, the API and Nginx run on Docker networks without published ports. Production uses Mailgun over authenticated SMTP with STARTTLS. Use port 587 and the SMTP host for your verified sending domain's region. Set the SMTP username, password and sender in the deployment environment. Mailpit is used by the local Compose stack.

1. Copy `deploy/production.env.example` to `.env.production`, set the domain, replace the example credentials and restrict access to that file. Keep the environment file and backups outside the build context or in its ignored paths. If you change the ingress subnet, set the Caddy IP within that subnet. The API accepts forwarded headers from that address only.
2. Start SQL Server for first-time provisioning with `docker compose --env-file .env.production -f docker-compose.production.yml up -d sqlserver`. Using `sqlcmd` inside the container with an administrative account, create the `Finance` database and the two SQL logins and database users from the environment file. Grant the runtime account `db_datareader` and `db_datawriter` in `Finance`. Grant the dedicated migration user `db_owner` in `Finance`. Keep both accounts separate from `sa`.
3. Before an update, stop public traffic with `docker compose --env-file .env.production -f docker-compose.production.yml stop edge`. Back up `Finance` with SQL Server `BACKUP DATABASE` and copy the backup out of the container. Store encrypted copies of the database backup and `podlicz-production_protection-keys` volume off the VPS. Verify recovery by restoring both into a separate instance that uses the same `/app` content root. Preserve the previous key ring and content root if outstanding links need to survive a move from an existing deployment. Protect the key ring like a secret.
4. Run `docker compose --env-file .env.production -f docker-compose.production.yml up -d --build --force-recreate migrator` and check its exit status with `docker compose --env-file .env.production -f docker-compose.production.yml ps -a migrator`. Once it exits successfully, run `docker compose --env-file .env.production -f docker-compose.production.yml up -d --build`. This brings back Caddy after recreating the frontend and API. If the migration fails, keep Caddy stopped until the database and app are ready. The first sign-in after upgrading to cookie sessions starts a fresh session.
5. Before sharing the URL, verify HTTPS, log-in and log-out, and complete both account confirmation and password recovery using emails received through the live SMTP provider. Recovery and resend requests queue mail in memory, so a `202` acknowledges the request and a restart can interrupt delivery. Use the same Compose project name and preserve `sql-data`, `protection-keys` and `caddy-data` across releases. To recover from a database migration failure, keep application traffic stopped and restore the compatible application version and verified database backup.

## Test mode (in-memory database)

Test mode does not require SQL Server or Mailpit. Each application start creates a fresh in-memory database and seeds a demo budget, accounts, categories, and transactions for the current month.

1. Set the required local values in the current PowerShell session:

   ```powershell
   $env:Testing__DemoPassword = "DemoPassword123"
   ```

2. Start the API:

   ```powershell
   dotnet run --project src/Finance.Api --launch-profile "Test Mode (InMemory)"
   ```

3. In a second terminal, start the frontend:

   ```powershell
   npm run dev --prefix frontend
   ```

4. Sign in with `demo@podlicz.test` and the value configured in `Testing__DemoPassword`.

Test mode is enabled only when `ASPNETCORE_ENVIRONMENT` is `Testing`. All other environments require `ConnectionStrings:FinanceDb` to be configured.

## Localization

The API defaults to English and supports Polish. Validation and response messages use the request culture selected in this order:

1. `?culture=en` or `?culture=pl`
2. The standard ASP.NET Core culture cookie
3. The `Accept-Language` request header

Frontend requests should send the selected language as `Accept-Language` so API validation and response messages match the user interface. Localized texts are maintained in `src/Finance.Localization/Resources`.

## Database migrations

The database is initialized by the migration in `src/Finance.Infrastructure/Data/Migrations`. Apply migrations as a controlled deployment step; the API does not apply migrations when it starts:

```powershell
dotnet ef database update --project src/Finance.Infrastructure --startup-project src/Finance.Api
```

Apply the migrations before deploying the updated API. `EnforceRootCategoryNames` adds a unique index on root names per wallet and transaction type. For existing duplicates, it keeps one name and assigns available numeric suffixes to the others while retaining category IDs and their transaction and subcategory references. Deploy the frontend and API together so the frontend can read the standardized error details and confirm email changes.

Wallet invitations use the same SMTP configuration as email confirmation. The production frontend URL comes from `PODLICZ_DOMAIN`. For local links, set `FINANCE_FRONTEND_URL` with Docker Compose or `Mailpit__FrontendUrl` when running the API directly.

Reminder emails reuse the same SMTP settings. Enable Web Push by generating a VAPID key pair once (for example with `npx web-push generate-vapid-keys`) and setting `PODLICZ_VAPID_PUBLIC_KEY`, `PODLICZ_VAPID_PRIVATE_KEY`, and `PODLICZ_VAPID_SUBJECT` in the Compose environment. Use a contact such as `mailto:ops@example.com` for the subject. Keep the private key in deployment secrets and reuse the pair across releases. Devices must subscribe again after a key rotation. Push requires HTTPS in production.

After applying migrations, use **Notifications** to enable the channels and subscribe a device. Add a personal reminder due today and choose the current time or an earlier time today. Verify that SMTP receives the email and that push arrives with the browser tab closed. On iOS and iPadOS, repeat the check from Podlicz added to the Home Screen. The worker retries delivery during the scheduled day in `Europe/Warsaw`.

## Verification

Run the backend test suite with:

```powershell
dotnet test tests/Finance.Tests/Finance.Tests.csproj
```

For SQL Server integration tests, apply the migrations to a dedicated test database whose name begins with `Finance_Sharing_Verification` and set `FINANCE_SHARING_TEST_SQL` to its connection string before running the suite. The migration regression creates and removes a separate test database on the same server, so the test login needs permission to create databases.
