# ADR-001: Modular monolith for the backend

- **Status:** Accepted
- **Date:** 2026-12-02

## Context

- One small business domain: quotes, policies, endorsements, cancellations, and premium movements share the same data and invariants. It is one bounded context.
- Core operations must be atomic. Issuing a policy marks the quote as used, creates the policy and its first version, and records the first premium movement. "A quote becomes at most one policy" (R02) is a uniqueness invariant.
- The users are Northgate's agents, tens to hundreds of people, not public internet traffic.
- The exercise is time-boxed to about 4 hours, and a reviewer must run backend and frontend together from a clean checkout.

## Decision

Build a **single deployable ASP.NET Core Web API**, split internally into modules with explicit boundaries:

| Module | Responsibility |
|---|---|
| Rating | Pure functions: rate by business type, large-value loading, minimum premium, pro-rata. No database. |
| Quotes | Create quote, expiry, review rule (R07). |
| Policies | Issue, endorse, cancel, versions. |
| Movements | Append-only premium movement ledger (NFR1). |
| Search | Read side: search, filter, and pagination (R06). |

Business rules live in a `Domain` project with no infrastructure references. The API is organized by feature (vertical slices). One relational database is used, so each operation runs in one local transaction.

## Consequences

**Positive**
- Atomic operations with a plain database transaction: no saga, outbox, or eventual consistency.
- One process to run, debug, and test. Clean-checkout setup is `docker compose up` (database, API, and frontend; ADR-002).
- Fast to build within the time box.

**Negative / accepted trade-offs**
- Modules are deployed together: a change to Rating redeploys everything.
- All modules share one database's capacity.

**How it scales**
- *Traffic:* the API is stateless (acting agent comes in a header, "today" from `TimeProvider`, no session), so it scales horizontally behind a load balancer.
- *Data:* the database is the bottleneck. Move PostgreSQL to a managed service (ADR-002), add search indexes, and send read-only search and history to a read replica.
- *Team / change rate:* module boundaries allow extraction later (strangler fig). The first candidate is **Rating**: it has no database and is the most likely to change on its own release cycle. Extraction replaces an in-process interface with an HTTP call.

## Alternatives considered

1. **Clean Architecture (layered / onion) monolith** — Domain → Application (use cases, CQRS) → Infrastructure → API. Strong dependency rules and familiar to .NET teams, but more ceremony than the time box allows, and it splits one feature across four projects. Its best part, a pure Domain project, is kept.
2. **Microservices** (Rating, Policy, Search services, events, gateway) — independent deployment and scaling, but issuing a policy becomes a distributed transaction (saga, outbox, idempotency), search becomes eventually consistent, and operations need container orchestration. The cost is not justified by one small domain and one team. Rejected.

## What would change this decision

- Separate teams owning rating and policy administration with different release cycles.
- A public quoting channel with traffic very different from the agent back office.
- Regulatory or security requirements to isolate parts of the system.
