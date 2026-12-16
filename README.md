# Dormitory and Maintenance Request Management System

Housing, utility billing and repair requests for a student dormitory, in one web app.

[Live demo](https://khanhlc2005.github.io/Dormitory-Management-System/) · [API docs (Swagger)](https://dorm-api-ssi05-cmh9hgc4cagsczb3.japaneast-01.azurewebsites.net/swagger) · [Documentation](#documentation)

[![CI](https://github.com/Khanhlc2005/Dormitory-Management-System/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Khanhlc2005/Dormitory-Management-System/actions/workflows/ci.yml)
[![License: Apache 2.0](https://img.shields.io/badge/license-Apache%202.0-blue)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![React](https://img.shields.io/badge/React-19-20232A)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1)

**A dormitory management system that covers housing, invoices and repairs. Each of its five roles sees only the work it is allowed to do. Contracts, utility readings and payments are checked on the server.**

Built with ASP.NET Core Web API (.NET 10), EF Core, PostgreSQL, and React with TypeScript. This is a course project for Software Systems Integration (SSI-05).

## What it does

| Area | What you get |
|---|---|
| Housing | Buildings, rooms and room furniture, with occupancy calculated from contracts against the room capacity |
| Residents | Self-registration, then approval or rejection by an administrator |
| Contracts | A room never holds more people than its capacity on any day, and a resident has no overlapping contracts; enforced in the service under row locks and by a database constraint |
| Utility readings | Manual entry, plus XML import and export validated against an XSD |
| Invoices | Monthly invoices with rent prorated by days of stay and utilities split between residents |
| Payments | Payment records, outstanding balances and overdue invoices |
| Repairs | Requests, staff assignment and status history |
| Dashboard | Occupancy, revenue, consumption and repair figures, for staff roles |
| Audit log | A record of changes, visible to the administrator and the manager |

## Roles

| Role | What it can do |
|---|---|
| Dormitory Administrator | Manage buildings, rooms and furniture; approve residents; create and terminate contracts; record readings; assign repairs; view invoices, dashboard and audit log |
| Resident | Register; view and update their profile; view their contracts and invoices; create and cancel their repair requests |
| Maintenance Staff | View buildings, rooms and furniture; record and import readings; update repair status; view the dashboard |
| Finance Officer | Manage tariffs; generate and cancel invoices; record payments; export readings; view residents, contracts and the dashboard |
| Manager | Read-only access to housing, residents, contracts, invoices, readings, tariffs, repairs, dashboard and audit log |

## Screenshots

Taken on a local build with fake seed data. A few labels in the dashboard are still in Vietnamese.

![Dashboard with occupancy, revenue, overdue and repair figures](docs/evidence/e2e-m1/07-dashboard-after-payment.png)
*Dashboard after recording a payment.*

![Furniture and contracts of one room](docs/evidence/e2e-m1/02-drilldown-room.png)
*Drill-down from a building to a room: its furniture and contracts.*

![Contracts filtered by room](docs/evidence/e2e-m1/05-contracts-bed.png)
*Contracts filtered by room (screenshot taken before D-98, when contracts still pointed at beds).*

## Quick start

You need the .NET 10 SDK or later, Node 22 or later, and Docker.

1. Copy `.env.example` to `.env`, set `POSTGRES_PASSWORD`, then start the database:

   ```bash
   docker compose up -d db
   ```

2. Set the configuration with user-secrets. Do not commit these values; replace everything in `<...>`.

   ```bash
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=dorm;Username=dorm;Password=<POSTGRES_PASSWORD>" --project Dorm.Api
   dotnet user-secrets set "Jwt:Key" "<random string of at least 32 characters>" --project Dorm.Api
   dotnet user-secrets set "Database:MigrateOnStartup" "true" --project Dorm.Api
   dotnet user-secrets set "Seed:Enabled" "true" --project Dorm.Api
   dotnet user-secrets set "Seed:DemoPassword" "<password with upper case, lower case, a digit and a symbol>" --project Dorm.Api
   # Optional: full demo data
   dotnet user-secrets set "Seed:HousingDemo" "true" --project Dorm.Api
   dotnet user-secrets set "Seed:BillingDemo" "true" --project Dorm.Api
   ```

3. Start the backend. Swagger is at http://localhost:5074/swagger.

   ```bash
   dotnet run --project Dorm.Api
   ```

4. Start the frontend at http://localhost:5173. Vite proxies `/api` to port 5074.

   ```bash
   cd dorm-web && npm ci && npm run dev
   ```

5. Sign in with one of the demo accounts. The password is the `Seed:DemoPassword` you chose.

   | Email | Role |
   |---|---|
   | `admin@dorm.test` | Dormitory Administrator |
   | `resident@dorm.test` | Resident |
   | `staff@dorm.test`, `staff2@dorm.test` | Maintenance Staff |
   | `finance@dorm.test` | Finance Officer |
   | `manager@dorm.test` | Manager |

6. Run the tests. The backend tests need Docker.

   ```bash
   dotnet test Dorm.sln
   cd dorm-web && npm test
   ```

The password for the live demo is not published in this repository.

## Architecture

```mermaid
flowchart LR
    A["React SPA<br/>GitHub Pages"] -->|"HTTPS + JWT"| B["ASP.NET Core API<br/>Azure App Service"]
    B -->|"EF Core"| C[("PostgreSQL<br/>Azure Flexible Server")]
    classDef plain fill:#ffffff,stroke:#000000,color:#000000
    class A,B,C plain
    linkStyle default stroke:#000000
```

- **Two layers against double booking.** Row locks on the room and the resident, a per-day capacity check, then a database exclusion constraint for the resident (D-99).
- **Terminated contracts keep their place** until their new end date (D-90, D-99).
- **Shared utilities** are split across all contracts with days in the room; the remainder goes to the smallest contract id (D-78).
- **XML import is all or nothing.** Any error returns a list of problems and writes no rows (D-67).
- **Residents see only their own data.** Opening another resident's invoice returns 403 (D-75).

Decision codes refer to [docs/DECISIONS.md](docs/DECISIONS.md).

## Deploy

- **Backend:** Azure App Service (Linux, .NET 10, Japan East) with Azure Database for PostgreSQL Flexible Server (Japan East). The resource group `rg-dorm-ssi05` is in Southeast Asia (D-46).
- **Backend URL:** https://dorm-api-ssi05-cmh9hgc4cagsczb3.japaneast-01.azurewebsites.net, with `/swagger` and `/health` (D-71).
- **Frontend:** GitHub Pages. `.github/workflows/frontend.yml` runs when a merge into `main` changes `dorm-web/`. It needs Settings → Pages → Source: GitHub Actions, the repository variable `VITE_API_URL` set to the backend URL, and `Cors__Origins__0` = `https://khanhlc2005.github.io` on App Service.
- **CI/CD:** `.github/workflows/ci.yml`. Pull requests only build and test; a merge into `main` also runs the `deploy` job.

Set these under App Service → Application settings. Never commit their values.

| Setting | Purpose |
|---|---|
| `ConnectionStrings__Default` | Database connection |
| `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience` | Token signing and validation |
| `Database__MigrateOnStartup` | Apply migrations at startup |
| `Seed__Enabled`, `Seed__DemoPassword` | Seed roles and demo users |
| `Seed__HousingDemo` | 55 residents and demo contracts (D-94) |
| `Seed__BillingDemo` | Demo billing data (D-89) |
| `Cors__Origins__0` | Allowed frontend origin |

## Documentation

| Doc | What's covered |
|---|---|
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Components, request pipeline, data relations, contract creation, CI/CD |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Design decisions and their reasons (Vietnamese) |
| [docs/CRUD-PATTERN.md](docs/CRUD-PATTERN.md) | The CRUD pattern used by the API (Vietnamese) |
| [docs/xml-samples/README.md](docs/xml-samples/README.md) | Sample XML files for reading import and export |
| [Business rule test matrix](docs/evidence/br-test-matrix-m1.md) | Which tests cover the Housing rules |
| [Local end-to-end evidence](docs/evidence/e2e-m1/README.md) | An end-to-end run on a local machine and its open issues |
| [Postman collection](postman/Dorm_Housing_M1.postman_collection.json) | Auth and Housing requests (D-97) |
| [AGENTS.md](AGENTS.md) | Team rules: structure, API conventions, git workflow |

## Team and contributing

| Member | Module |
|---|---|
| Bùi Nam Khánh | M1: Housing and Access |
| Nguyễn Ngọc Tiến | M2: Metering and Billing |
| Vũ Duy Khánh | M3: Service, Dashboard and shared kit |

- Branch names follow `<type>/<module>-<description>`, for example `feat/billing-tariff`.
- Do not commit on `main`. Open a small pull request, pass CI and get a teammate's review.
- Use Conventional Commits. The full rules are in [AGENTS.md](AGENTS.md).

## License

[Apache License 2.0](LICENSE).
