# ADR-002: PostgreSQL with EF Core, run with Docker Compose

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D2 (also D3, D4, D5, D6, D11)

## Context

- The domain needs real relational guarantees, not just storage:
  - **Transactions** — issue, endorsement, and cancellation each write several rows that must be stored together or not at all (`premium-ledger` "Atomic recording").
  - **Unique indexes** — a quote becomes at most one policy even under concurrent requests (A21, unique `Policies.QuoteId`); quote and policy numbers are unique.
  - **Triggers** — the database itself must reject updates and deletes of premium movements (NFR1, ADR-005).
  - **Optimistic concurrency** — concurrent changes to the same quote or policy are detected (A21).
- Money must be exact (ADR-004). A database with a native decimal type keeps it exact in storage too.
- The solution should look like something that can go to production: concurrent writers, a server database, and the same engine in development, tests, and runtime.
- A reviewer must run backend and frontend together from a clean checkout. **Installing Docker is an accepted prerequisite**, stated in the README; nothing else (no .NET SDK, no Node) should be needed just to run the application.
- Integration tests must run against the same engine as the application, so constraints and triggers are actually exercised.

## Decision

**Database:** **PostgreSQL 18** through **EF Core** (`Npgsql.EntityFrameworkCore.PostgreSQL`).
- Schema, unique indexes, `Version` concurrency tokens, and the append-only triggers (ADR-005) are created by **EF Core migrations applied by the API at startup**.
- Money columns are `numeric(12,2)`; business dates are `date` (`DateOnly`); timestamps are `timestamptz` (UTC `DateTimeOffset` from `TimeProvider`).
- Each request that writes calls `SaveChanges` once, so EF Core wraps its changes in one transaction.
- A unique-index violation is recognised by PostgreSQL error code `23505` and mapped to 409 CONFLICT (ADR-003).

**Containers:** one `prueba/compose.yaml` with three services:

| Service | Image | Port on the host | Notes |
|---|---|---|---|
| `db` | `postgres:18` | 5432 (override with `NORTHGATE_DB_PORT`) | Named volume at `/var/lib/postgresql` (the layout of the 18+ images); healthcheck with `pg_isready` |
| `api` | built from `prueba/src/backend/Dockerfile`, runtime `mcr.microsoft.com/dotnet/aspnet:10.0` | 5080 | Starts after `db` is healthy; `ASPNETCORE_HTTP_PORTS=5080`; connection string from `ConnectionStrings__Northgate`; `ASPNETCORE_ENVIRONMENT=Development` so the seed loads |
| `web` | built from `prueba/src/frontend/Dockerfile` (Node build stage, then `nginx`) | 4200 | Serves the built Angular app with a fallback to `index.html` for client routes; forwards `/api/` to `http://api:5080` |

- Run everything: `docker compose up --build` from `prueba/`, then open `http://localhost:4200`.
- Reset the data: `docker compose down -v`.
- Day-to-day development: `docker compose up db`, then `dotnet run` and `ng serve` on the host (the Angular dev proxy forwards `/api` to `http://localhost:5080`).
- The database password is a **development-only value** written in the compose file and named as such. The repository is public and holds no real credentials.

**Tests:** integration tests use **Testcontainers** (`Testcontainers.PostgreSql`) with the same `postgres:18` image: one container per test run, and a fresh database per test copied from a migrated template database (design.md D11). `dotnet test` therefore needs Docker running.

## Consequences

**Positive**
- Development, tests, and runtime use the same engine: triggers, unique-index errors, decimal storage, and concurrency behave the same everywhere.
- Real concurrent writers; concurrency scenarios (A21) run against real parallel transactions.
- Money is stored as an exact decimal (`numeric`), not text.
- PostgreSQL migrations alter tables in place, so the append-only triggers are not lost when a later migration changes `PremiumMovements`.
- The reviewer needs only Docker to run the whole solution.
- The production path is short: point the connection string at a managed PostgreSQL; the scaling path in ADR-001 (read replica for search and history) applies directly.

**Negative / accepted trade-offs**
- **Docker is required** to run the application and the integration tests. On Windows that means Docker Desktop with WSL2. This is stated at the top of the README.
- The first `docker compose up --build` downloads images and builds the API and frontend; it takes minutes, not seconds.
- The test suite starts a container once per run (a few seconds) and is slower than an in-process database.
- Three Dockerfiles or services, and an nginx configuration, to maintain.
- Trigger SQL is PostgreSQL-specific (PL/pgSQL). A change of engine rewrites it (ADR-005).
- The API image must not be an Alpine or "chiseled" variant: those lack the time zone data needed for `Europe/Madrid` (ADR-004). The startup check fails fast if this is broken.

## Alternatives considered

1. **SQLite file database** (the first choice in this design, proposed by the AI; changed after the human review of that draft, see `ai-log.md`) — runs with no installation at all, and supports transactions, unique indexes, and triggers. Rejected: it allows one writer at a time, the EF Core provider stores `decimal` as text, case-insensitive matching folds only ASCII letters, and migrations that rebuild a table drop its triggers. Tests would pass on an engine nothing like a production database. Its only real advantage, zero setup, matters less once Docker is an accepted prerequisite.
2. **SQL Server in a container** — equally robust and familiar to .NET teams, but the image is several times larger and slower to start, and it uses more memory on reviewers' machines. PostgreSQL gives the same guarantees with a lighter footprint. Rejected.
3. **SQL Server LocalDB** — Windows-only. Rejected.
4. **EF Core InMemory provider** — no unique indexes, no real transactions, no triggers. Tests would pass while the A21 and NFR1 guarantees went unverified. Rejected.
5. **Containerize only the database** (reviewer runs `dotnet run` and `ng serve`) — fewer files, but the reviewer then also needs the .NET 10 SDK and Node 24. Rejected for running the solution; kept as the development workflow.
6. **SQLite in tests, PostgreSQL at runtime** — tests without Docker, but triggers, error codes, and decimal storage differ between the two, so the tests would not prove the runtime behavior. Rejected.

## What would change this decision

- A reviewer or CI environment where Docker is not available → fall back to SQLite for a demo build only, accepting the limits listed above.
- Production hosting on a managed database → keep PostgreSQL; replace the compose file with the platform's deployment and a managed secret for the connection string.
