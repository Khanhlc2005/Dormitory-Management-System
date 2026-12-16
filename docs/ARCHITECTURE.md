# System architecture: Dormitory and Maintenance Request Management (SSI-05)

This document describes the code on `main` at the time of writing. Design decisions are in [DECISIONS.md](DECISIONS.md) and the CRUD pattern is in [CRUD-PATTERN.md](CRUD-PATTERN.md), both in Vietnamese.

## 1. Overview

```text
+---------------------------+
|  Browser                  |
|  React SPA (HashRouter)   |<---- static files ---- GitHub Pages
|  TanStack Query + Axios   |
+-------------+-------------+
              |
              | HTTPS, JSON/XML, header "Authorization: Bearer <JWT>"
              v
+---------------------------------------------+
|  Azure App Service (Linux, Japan East)      |
|  ASP.NET Core Web API (.NET 10)             |
|                                             |
|  Controllers -> Services -> AppDbContext    |
+-------------+-------------------------------+
              |
              | Npgsql (EF Core 10)
              v
+---------------------------------------------+
|  Azure Database for PostgreSQL              |
|  Flexible Server                            |
+---------------------------------------------+
```

Local development: the API runs on port 5074, Vite on port 5173 (proxying `/api`), and PostgreSQL 16 in Docker Compose.

## 2. Backend projects

```text
+----------------+     +-------------------+     +----------------------+
|  Dorm.Api      |     |  Dorm.Application |     |  Dorm.Infrastructure |
|  Controllers   |---->|  Services         |---->|  Entities            |
|  Program.cs    |     |  DTOs             |     |  Configurations      |
|  Auth, CORS,   |     |  Validators       |     |  AppDbContext        |
|  Swagger, XSD  |     |                   |     |  Migrations, Seed    |
+----------------+     +-------------------+     +----------------------+
         ^
         |
+----------------+
|  Dorm.Tests    |  xUnit, WebApplicationFactory, Testcontainers (real PostgreSQL)
+----------------+
```

## 3. Modules and owners

```text
                 Access + Housing (M1)   Billing (M2)          Service (M3)
                 ---------------------   -------------------   --------------------
Controllers      Auth, Buildings,        Tariffs, Readings,    Repairs, Dashboard,
                 Rooms, Furniture,        Invoices, Payments    AuditLogs
                 Residents, Contracts
Web screens      features/housing        features/billing      features/service
                          |                       |                      |
                          +-----------------------+----------------------+
                                                  |
                                          AppDbContext (shared)
                                                  |
                                             PostgreSQL
```

Modules do not call each other's services. A module that needs another module's data reads the tables through `DbContext`. The shared kit (M3) provides paging, error handling, CORS, Swagger and audit logging.

## 4. Request pipeline

```text
request
   |
   v
Exception handler  (every exception -> ProblemDetails; 409 carries "ruleCode")
   |
Swagger  (/swagger)
   |
HTTPS redirection
   |
CORS  (origins come from the Cors:Origins setting)
   |
Authentication  (JWT: issuer, audience, signature, lifetime)
   |
Authorization  ([Authorize(Roles = ...)])
   |
Controller -> Service (FluentValidation + business rules) -> AppDbContext
                                                               |
                                              AuditSaveChangesInterceptor
                                                               |
                                                               v
                                                           PostgreSQL
```

`GET /health` returns 200 when the database is reachable and 503 otherwise.

At startup the app loads the XSD (and stops if that fails), applies migrations if `Database:MigrateOnStartup` is on, then runs the Access, Housing, Billing and Service seeds in that order.

## 5. Main data relationships

`1 ---< N` means one-to-many. Foreign keys between business tables use `Restrict`.

```text
Building 1---< Room 1---< Contract >---1 Resident 1---1 AspNetUsers
                |      |               |             |
                |      |               |             +---< MaintenanceRequest >---1 Room
                |      +---< RoomFurniture
                |                      |
                |                      +---< Invoice 1---< InvoiceLine >---1 UtilityReading
                |                                 |
                |                                 +---< Payment
                |
                +---< UtilityReading >---1 Tariff

MaintenanceRequest 1---< Assignment
MaintenanceRequest 1---< RequestStatusHistory
AspNetUsers        1---< AuditLog
```

- Each resident has exactly one account (`Resident.UserId` is unique).
- "Room full" (places taken against `Capacity`, D-98/D-99) and "contract expired" are not stored. They are computed from contract dates in the `Asia/Ho_Chi_Minh` time zone.

## 6. Creating a contract (`POST /api/contracts`)

```text
Admin (web)                 API (ContractService)                     PostgreSQL
    |                              |                                       |
    |--- POST /api/contracts ----->|                                       |
    |                              |-- validate request (invalid -> 400)   |
    |                              |-- BEGIN ----------------------------->|
    |                              |-- 1. Room     FOR UPDATE ------------>|
    |                              |-- 2. Resident FOR UPDATE ------------>|
    |                              |-- 3. Building FOR SHARE ------------->|
    |                              |      Room/Resident not found -> 404   |
    |                              |-- check the resident may sign         |
    |                              |-- BR-05 room/building deactivated     |
    |                              |-- BR-11 room full on some day ------->|
    |                              |-- BR-12 resident period overlaps ---->|
    |                              |-- INSERT (copy the rent, BR-13) ----->|
    |                              |-- COMMIT ---------------------------->|
    |<-- 201 + Location -----------|                                       |
    |<-- 409 + ruleCode -----------|  (when a rule is broken)              |
```

Two date ranges overlap when `S1 <= E2` and `S2 <= E1` (both the first and last day count). A contract holds one place of the room on every day of its period; the room is full on a day when the places taken reach `Capacity` (BR-11, D-99). A terminated contract still holds its place until its new `EndDate`.

Concurrent requests are stopped from creating overlaps (BR-14) by two layers:

```text
Layer 1: row locks in a fixed order, Room -> Resident -> Building (avoids deadlocks)
Layer 2: exclusion constraint in the database
           ex_contracts_resident_period  -> 409 BR-12
         (the room capacity is checked under the Room lock, there is no database constraint for it)
         deadlock / serialization failure -> 409 BR-14
```

## 7. CI/CD

```text
Pull request ----> CI: backend (build + test), frontend (npm ci + build)
      |
      +----------> Secret scan
      |
   review + merge
      |
      v
main --+--> CI: backend, frontend --> deploy (publish -> App Service -> /health)
       |
       +--> Deploy frontend (when dorm-web/ changes): test + build -> GitHub Pages
```

- The `deploy` job runs only on a push to `main`, so pull requests never touch deploy secrets.
- `ci.yml` ignores changes that only touch `docs/**` or `.md` files.
- Secrets live in GitHub Secrets and App Service Application settings, not in the repository.
