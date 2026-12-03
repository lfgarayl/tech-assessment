# ADR-002: PostgreSQL with EF Core, run with Docker Compose

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D2 (details: D5, D6, D11)

## Context

- The domain needs real relational guarantees: transactions for multi-row changes (`premium-ledger` "Atomic recording"), unique indexes (one policy per quote, A21), triggers (append-only ledger, NFR1), and optimistic concurrency (A21).
- Money must stay exact in storage as well as in code (ADR-004).
- The solution should behave like something that can go to production: concurrent writers, a server database, and the same engine in development, tests, and runtime.
- A reviewer must run backend and frontend together from a clean checkout. **Installing Docker is an accepted prerequisite**, stated in the README; nothing else (no .NET SDK, no Node) should be needed to run the application.

## Decision

- Use **PostgreSQL 18** through **EF Core** (Npgsql provider). Migrations, applied by the API at startup, create the schema, indexes, concurrency tokens, and triggers.
- Run the whole solution — database, API, and frontend — with **Docker Compose**: one command to start, one to reset.
- Integration tests run against the **same PostgreSQL image** through Testcontainers.

Service layout, column types, healthchecks, the seed flag, and the test fixture are in design.md D2 and D11.

## Consequences

**Positive**
- One engine everywhere: triggers, unique-index errors, decimal storage, and concurrency behave the same in tests and at runtime.
- Real concurrent writers; the A21 scenarios run against real parallel transactions.
- Money is an exact `numeric` in the database.
- PostgreSQL alters tables in place, so later migrations do not drop the append-only triggers.
- The reviewer needs only Docker. The production path is short: point the connection string at a managed PostgreSQL (ADR-001, *How it scales*).

**Negative / accepted trade-offs**
- Docker is required to run the application and the integration tests (on Windows, Docker Desktop with WSL2).
- The first `docker compose up --build` downloads images and builds; it takes minutes.
- Tests start a container once per run and are slower than an in-process database.
- Trigger SQL is PostgreSQL-specific; a change of engine rewrites it (ADR-005).
- Migrations at startup assume one API instance. With several, migrations become a separate deployment step.

## Alternatives considered

1. **SQLite file database** (the first choice in this design, proposed by the AI; changed after the human review of that draft, see `ai-log.md`) — no installation at all, with transactions, unique indexes, and triggers. Rejected: one writer at a time, `decimal` stored as text, case-insensitive matching only for ASCII, and migrations that rebuild a table drop its triggers. Tests would pass on an engine unlike a production database, and its one advantage, zero setup, matters less once Docker is accepted.
2. **SQL Server in a container** — equally robust, but a much larger image that starts more slowly and uses more memory on reviewers' machines. Rejected.
3. **EF Core InMemory provider** — no unique indexes, transactions, or triggers; tests would not verify A21 or NFR1. Rejected.
4. **Only the database in a container** — fewer files, but the reviewer would also need the .NET 10 SDK and Node 24. Rejected for running the solution; kept as the development workflow.
5. **SQLite in tests, PostgreSQL at runtime** — tests without Docker, but triggers, error codes, and decimal storage would differ, so tests would not prove runtime behavior. Rejected.

## What would change this decision

- An environment where Docker is not available → a SQLite demo build only, accepting the limits above.
- Production hosting → keep PostgreSQL on a managed service; replace compose with the platform's deployment and a managed secret for the connection string.
