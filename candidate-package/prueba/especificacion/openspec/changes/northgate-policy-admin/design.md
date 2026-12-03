# Design

## Context

Greenfield: `prueba/src/backend/`, `prueba/src/frontend/`, and `prueba/tests/` are empty. Motivation and scope: see `proposal.md`. Behavior: see `specs/`. Toolchain available: .NET 10 SDK, Node 24, Angular 21 (chosen for the broadest Node support on reviewers' machines). A reviewer must be able to run backend and frontend together from a clean checkout; Docker is the one accepted prerequisite (ADR-002).

## Goals / Non-Goals

**Goals:**
- One rating and pro-rata implementation, in a pure domain library, covered by the spec scenarios as tests.
- The contract in `../../../contract/openapi.yaml` is the single interface between frontend and backend, so both can be built in parallel.
- Every spec scenario maps to at least one automated test whose name contains the scenario name.

**Non-Goals:**
- Production hosting and authentication.
- Observability backends: metrics, distributed tracing, dashboards, log storage. In scope: structured JSON console logs through middleware, one entry per request and one per unexpected error, joined by `traceId`, plus health endpoints (D13, ADR-006).
- A generic rules engine for rating or review: rates are code constants from the statement; review thresholds are configuration.
- Offline support or optimistic UI in the frontend.

## Decisions

### D1. Solution structure — modular monolith (ADR-001)
```
prueba/src/backend/
  Northgate.slnx
  Northgate.Domain/        rating, term, pro-rata, quote and policy rules; no infrastructure references
  Northgate.Api/           Minimal API endpoints grouped by feature (Quotes, Policies, Reference),
                           EF Core DbContext + migrations, error handling, middleware, composition root
  Dockerfile
prueba/src/frontend/       Angular app; Dockerfile and nginx.conf
prueba/tests/
  Northgate.Domain.Tests/  xUnit, pure unit tests of the domain
  Northgate.Api.Tests/     xUnit + WebApplicationFactory integration tests over HTTP
                           (frontend unit tests live next to the code, see D10)
prueba/compose.yaml        db (PostgreSQL) + api + web, see D2
```
Two backend projects, not four: the Domain project keeps business rules testable without infrastructure; a separate Application/Infrastructure split would add ceremony without value at this size. *Alternative:* full Clean Architecture layering — rejected in ADR-001.

Mapping to the ADR-001 modules: `Northgate.Domain` has one folder per module (`Rating`, `Quotes`, `Policies`, `Movements`). The API's endpoint groups follow the URL resources: `Quotes` (Quotes module, including review), `Policies` (Policies, Movements, and the Search read side), and `Reference` (Rating constants and review options).

### D2. Persistence and runtime — PostgreSQL with EF Core, Docker Compose (ADR-002)
- PostgreSQL 18 through `Npgsql.EntityFrameworkCore.PostgreSQL`. Schema, indexes, concurrency tokens, and triggers (D5, A21) are created by EF Core migrations that the API applies at startup.
- Column types: money `numeric(12,2)`; business dates `date` (`DateOnly`); timestamps `timestamptz`, held in code as UTC `DateTime` (`TimeProvider.GetUtcNow().UtcDateTime`) so the API serializes them with `Z`, as in the contract.
- `prueba/compose.yaml` runs three services:
  - `db` — `postgres:18`, host port **5433** (override with `NORTHGATE_DB_PORT`; not 5432, which a locally installed PostgreSQL often holds — `dotnet run` would otherwise connect to it), named volume at `/var/lib/postgresql` (the layout of the 18+ images), development-only password. Healthcheck `pg_isready -h 127.0.0.1 -U <user> -d <db>`: plain `pg_isready` uses the Unix socket and can pass while the image's temporary init server is still running.
  - `api` — port 5080; image built from `prueba/src/backend/Dockerfile` (SDK build stage, runtime `mcr.microsoft.com/dotnet/aspnet:10.0`, the default Ubuntu tag — not Alpine or chiseled, which lack time zone data; `curl` installed for the healthcheck; runs as the non-root `app` user via `USER $APP_UID`). Environment: `ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_HTTP_PORTS=5080`, `ConnectionStrings__Northgate`, `Seed__Enabled=true`. Starts when `db` is healthy; `restart: on-failure`; healthcheck `curl -f http://localhost:5080/health/ready`.
  - `web` — port 4200; nginx serving the built Angular app with a fallback to `index.html` for client routes and `/api/` forwarded to `http://api:5080`. Starts when `api` is healthy.
- Run: `docker compose up --build` in `prueba/`. Reset: `docker compose down -v`. Development: `docker compose up db`, then `dotnet run` (environment Development) and `ng serve` on the host.
- **Seed:** loaded only when `Seed:Enabled` is true and the database is empty. `appsettings.json` sets it to false; `appsettings.Development.json` and compose set it to true; tests leave it false. It is a flag, not an environment check, so tests and the compose run are not tied to the Development environment.
- **No retrying execution strategy** (`EnableRetryOnFailure` is not used): database availability at startup is handled by the healthcheck and `restart: on-failure`, and explicit transactions (D5, D6) stay simple. If retries are added later, every explicit transaction must run inside `CreateExecutionStrategy().ExecuteAsync`.

*Alternatives:* SQLite (no setup, but one writer, decimal stored as text, ASCII-only case folding, triggers lost on table rebuilds); SQL Server container (heavier); EF InMemory (no constraints, transactions, or triggers); database-only containers (the reviewer would also need the .NET SDK and Node). See ADR-002.

### D3. Errors — RFC 9457 Problem Details with stable codes (ADR-003)
One **Problem Details writer** builds every error response: `type` (`https://northgate.example/errors/<code in kebab-case>`, as in the contract examples), `title`, `status`, `detail`, `code`, `traceId`, and `errors` for validation. It also stores `code` in `HttpContext.Items` for the request log (D13). Every path below goes through it.

- **Request validation** with FluentValidation; each rule declares the field error code from `specs/api-errors` (REQUIRED, OUT_OF_RANGE, …). Failures become 400 VALIDATION_FAILED with `errors` keyed by JSON field name.
- **Binding must not swallow field errors:**
  - `businessType` and `status` are bound as strings and checked by the validator (INVALID_VALUE), because an unknown enum value would otherwise fail the whole body.
  - Value fields in request DTOs (`insuredValue`, `newInsuredValue`, dates) are nullable, so a missing value is REQUIRED, not a default 0 that fails as OUT_OF_RANGE.
  - Query parameters `page` and `pageSize` are bound as strings and parsed by the validator: `page=abc` is INVALID_FORMAT on `page`.
- **Body parse failures:** `RouteHandlerOptions.ThrowOnBadRequest` is set to `true` in every environment (the framework default is true only in Development; otherwise it returns an empty 400). The resulting `BadHttpRequestException` is mapped by the exception handler: an inner `JsonException` with a property path (for example an unparseable date at `$.startDate`) becomes INVALID_FORMAT on that field; a body that is not JSON or an empty body becomes 400 VALIDATION_FAILED without `errors`. A wrong content type does not throw: the framework sets an empty 415, which the status-code pages turn into 400 VALIDATION_FAILED without `errors` (see below).
- **Order of 400 checks on a write:** (1) body parsing, (2) `X-Agent-Name` (AGENT_REQUIRED, endpoint filter registered first), (3) field validation (endpoint filter registered second). A malformed body without the header is VALIDATION_FAILED.
- **Path numbers** that do not match the number pattern are checked in the handler (no regex route constraint) and return 404 NOT_FOUND.
- **Framework-generated errors** (unmatched route, wrong method) have empty bodies by default. `AddProblemDetails` and `UseStatusCodePages` route them through the writer: 404 → NOT_FOUND, 405 → METHOD_NOT_ALLOWED, 415 → 400 VALIDATION_FAILED.
- **Exceptions:** domain rule violations throw a single `BusinessRuleException(code, detail)`. The global `IExceptionHandler` maps it to 422, `NotFoundException` to 404, and `DbUpdateConcurrencyException` to 409. A `DbUpdateException` whose inner exception is a `PostgresException` with SQL state `23505` (unique violation) is also 409. Anything else is 500 INTERNAL_ERROR without internals. The handler logs (D13).
- **`traceId`** is `Activity.Current.TraceId` as 32 hex characters, the same value the logging framework puts in its built-in `TraceId` scope (D13). ASP.NET Core creates an `Activity` for every request when logging is enabled; `HttpContext.TraceIdentifier` is the fallback if none exists.

*Alternative:* a Result type instead of exceptions — cleaner control flow, but more code per endpoint for the time box. Exceptions are confined to the domain boundary and mapped in one place.

### D4. Money, rounding, and time (ADR-004)
- `decimal` everywhere; one `Money.Round(decimal)` helper using `MidpointRounding.AwayFromZero`, called only at the end of each calculation (A01, A02).
- "Today" comes from one `BusinessClock` service: `TimeProvider.GetUtcNow()` converted to `Europe/Madrid` with `TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")`, returned as `DateOnly` (A11). A startup check resolves the zone, so a missing zone fails at start. Timestamps (`recordedAt`) are UTC from the same `TimeProvider`.
- Tests use `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing) to pin "today" to the scenario's date.
- Term end: `start.AddYears(1).AddDays(-1)`, except a 29 February start, which ends on 28 February of the next year (A07). Term days = `end.DayNumber − start.DayNumber + 1`; days remaining from E = `end.DayNumber − E.DayNumber + 1` (A05, A06).
- Money is stored as `numeric(12,2)`; values are already rounded or validated to 2 decimals before they are stored. Money is calculated in C# only: net premium is summed in memory from a policy's movements (a handful of rows).

### D5. Premium ledger is append-only (ADR-005)
- `PremiumMovements` table: no update or delete paths in code; the entity exposes no setters after construction.
- Triggers created in a migration (`migrationBuilder.Sql`):
  ```sql
  CREATE FUNCTION premium_movements_append_only() RETURNS trigger
  LANGUAGE plpgsql AS $$
  BEGIN
    RAISE EXCEPTION 'premium movements are append-only';
  END $$;

  CREATE TRIGGER premium_movements_no_update_delete
    BEFORE UPDATE OR DELETE ON "PremiumMovements"
    FOR EACH ROW EXECUTE FUNCTION premium_movements_append_only();

  CREATE TRIGGER premium_movements_no_truncate
    BEFORE TRUNCATE ON "PremiumMovements"
    FOR EACH STATEMENT EXECUTE FUNCTION premium_movements_append_only();
  ```
  `TRUNCATE` does not fire row-level DELETE triggers, hence the statement-level trigger. The migration's `Down` drops both triggers, then the function.
- **One transaction per write request.** Every write that produces a movement runs in one database transaction. For endorsement and cancellation this is the implicit transaction of a single `SaveChanges`. For quote creation and issue, which also allocate a number (D6), the handler opens an explicit transaction, allocates the number, calls `SaveChanges` once, and commits.

*Alternative:* event sourcing of the policy — fits NFR1 naturally but adds projections and rebuild logic; rejected for the time box, noted as a future option.

### D6. Data model
| Table | Key columns |
|---|---|
| `Quotes` | Id, QuoteNumber (unique), BusinessName, BusinessType, InsuredValue, StartDate, AnnualPremium, CreatedOn, CreatedAt, CreatedBy, ReviewRequired, ReviewReasons (JSON list of `{code, message}` with the message rendered at creation, so later configuration changes never alter it), ReviewOutcome, ReviewedBy, ReviewedAt, ReviewReason, Version (concurrency token) |
| `Policies` | Id, PolicyNumber (unique), QuoteId (**unique**, A21), BusinessName, BusinessNameSearch (upper-case invariant copy for case-insensitive search), BusinessType, TermStart, TermEnd, IsCancelled, CancellationEffectiveDate, IssuedAt, IssuedBy, Version (concurrency token) |
| `PolicyVersions` | Id, PolicyId, VersionNumber (unique per policy), EffectiveDate, InsuredValue, AnnualPremium, RecordedAt, RecordedBy |
| `PremiumMovements` | Id, PolicyId, VersionNumber, Type, EffectiveDate, Amount, RecordedAt, RecordedBy, Reason — append-only (D5) |
| `NumberSequences` | Prefix + Year (key), LastValue — next quote/policy number |

Statuses are derived, not stored: quote status from (policy exists, review outcome, today vs CreatedOn + 30, review required); policy status from (IsCancelled, today vs TermEnd). Search filters by status translate to the same conditions in the query.

**Number allocation** (A12, A21) is one atomic statement inside the request's explicit transaction (D5):
```sql
INSERT INTO "NumberSequences" ("Prefix", "Year", "LastValue") VALUES (@prefix, @year, 1)
ON CONFLICT ("Prefix", "Year") DO UPDATE SET "LastValue" = "NumberSequences"."LastValue" + 1
RETURNING "LastValue";
```
Concurrent requests serialize on the row (or on the first insert of a new year), so two quotes created at the same time get distinct consecutive numbers instead of a lost update. If the transaction rolls back, the number is not consumed.

Concurrency: an integer `Version` column on `Quotes` and `Policies` configured as an EF concurrency token. **Every** change increments it: a review decision on the quote; issue (the quote's `Version` is incremented, and its Issued status is derived from the new policy); an endorsement or cancellation on the policy, even though an endorsement otherwise only inserts `PolicyVersions` and `PremiumMovements` rows. A stale write raises `DbUpdateConcurrencyException` → 409. The unique index on `Policies.QuoteId` guarantees at most one policy per quote even if two requests pass the status check at once. `Version` is not exposed to clients (no ETag / If-Match): only overlapping requests are detected, which is what A21 requires.

Search: `BusinessNameSearch` stores `ToUpperInvariant()` of the trimmed name when the policy is written. The query is upper-cased the same way and matched on that column with `string.Contains`, which Npgsql translates to `strpos`, so `%` and `_` in the query need no escaping. The policy-number prefix match uses `StartsWith`, which Npgsql translates to `LIKE` with escaping. Case folding is defined by .NET, not by the database collation, so "CAFÉ" matches "Café" in every environment. Accent-insensitive matching is out of scope.

Ordering is stable for pagination: policies by `IssuedAt DESC, Id DESC`; quotes by `CreatedAt DESC, Id DESC`.

### D7. Review rule configuration (R07)
`appsettings.json`:
```json
"QuoteReview": {
  "GeneralThreshold": 1000000.00,
  "HazardousTrades": [ "Restaurant", "Workshop" ],
  "HazardousThreshold": 750000.00
}
```
Bound with `IOptions<QuoteReviewOptions>` and validated at startup (`ValidateOnStart`). The rule is evaluated once when a quote is created and the resulting reason codes are stored on the quote, so later configuration changes never alter existing quotes. To change the rule: set environment variables such as `QuoteReview__GeneralThreshold=800000` (in compose or the host) and restart the API; there is no live reload. `GET /api/reference` exposes the current values so the UI can explain the rule. Adding a new kind of condition (for example by postcode) is a code change: a new reason code and a new check in the domain's review policy.

### D8. API style
Minimal APIs, one endpoint group per feature (`/api/quotes`, `/api/policies`, `/api/reference`), matching the vertical slices of ADR-001. The `X-Agent-Name` header is checked by an endpoint filter on write endpoints (400 AGENT_REQUIRED). Enums are serialized as strings. A `POST` that creates a resource (quote, policy) returns 201 with a `Location` URI; a `POST` that records a change on an existing policy (endorsement, cancellation) returns 200 with the updated policy. No CORS: the browser always sees one origin, because the Angular dev server proxies `/api` to the API and, in Docker Compose, nginx in the `web` container forwards `/api/` to the `api` container. No API versioning: the contract is versioned as a file (`info.version`), and one client exists.

### D9. Contract summary
Full contract: `prueba/especificacion/contract/openapi.yaml`.

| Method | Path | Purpose | Success |
|---|---|---|---|
| GET | `/api/reference` | Business types and rates, rating constants, current review rule | 200 |
| POST | `/api/quotes` | Create and price a quote (R01, R07) | 201 Quote + `Location` |
| GET | `/api/quotes?status&page&pageSize` | List quotes, e.g. the review queue | 200 QuotePage |
| GET | `/api/quotes/{quoteNumber}` | Read a quote | 200 Quote |
| POST | `/api/quotes/{quoteNumber}/approve` | Approve review `{ reason }` | 200 Quote |
| POST | `/api/quotes/{quoteNumber}/reject` | Reject review `{ reason }` | 200 Quote |
| POST | `/api/policies` | Issue `{ quoteNumber }` (R02) | 201 PolicyDetail + `Location` |
| GET | `/api/policies?query&status&page&pageSize` | Search (R06) | 200 PolicyPage |
| GET | `/api/policies/{policyNumber}` | Detail, versions, movements (R05) | 200 PolicyDetail |
| POST | `/api/policies/{policyNumber}/endorsements` | `{ newInsuredValue, effectiveDate, reason }` (R03) | 200 PolicyDetail |
| POST | `/api/policies/{policyNumber}/cancellation` | `{ effectiveDate, reason }` (R04) | 200 PolicyDetail |

Errors on every endpoint: `application/problem+json` as specified in `specs/api-errors`; every operation also documents a `default` Problem Details response. Health endpoints (D13) are operational, not part of the frontend contract.

### D10. Frontend structure (Angular 21)
- Standalone components, signals for state, reactive forms, lazy-loaded feature routes:
  - `/quotes/new` — quote form; result shows premium, validity, review status and reasons.
  - `/quotes` — quote list with a "Pending review" filter (the review queue).
  - `/quotes/:quoteNumber` — quote detail with Issue / Approve / Reject actions as allowed by status.
  - `/policies` — search with status filter and pagination.
  - `/policies/:policyNumber` — detail: summary, versions, movements, endorsement and cancellation forms.
- API types generated from the OpenAPI file with `openapi-typescript` (types only, no runtime client and no Java dependency); thin hand-written services per feature use `HttpClient`.
- An HTTP interceptor adds `X-Agent-Name` from the agent name entered in the top bar (kept in `localStorage`; Write actions are disabled until it is set).
- Error handling: an `ApiError` model parsed from Problem Details; a form helper copies field errors onto the matching form controls; a notice service shows business and server errors, with messages mapped from `code` (fallback to `detail`). Network failures show a retry message; the frontend does not retry writes automatically. The frontend never calculates premiums.

### D11. Testing strategy
- **Domain unit tests** — every premium-rating scenario and the domain rules of the other capabilities, data-driven where the spec gives several values.
- **API integration tests** — `WebApplicationFactory` with `FakeTimeProvider` and a real PostgreSQL from **Testcontainers** (`Testcontainers.PostgreSql`, image `postgres:18`); one test per HTTP-observable scenario (status codes, error codes, payloads, triggers, concurrency). Docker must be running.
  - The test host runs in environment `Testing`, with `Seed:Enabled` false, so tests see the same framework behavior as production and start from empty data.
  - One container per test run (an xUnit collection fixture). Migrations are applied once to a template database; each test gets a fresh database with `CREATE DATABASE <unique name> TEMPLATE <template>`. PostgreSQL refuses to copy a template that has open connections, so the fixture clears the Npgsql connection pool after migrating the template (or connects to it with `Pooling=false`).
  - Rows are never deleted between tests: the append-only triggers (D5) reject that by design.
  - **Test-only endpoints** (for cross-cutting behavior before the real routes exist) are added by an `IStartupFilter` registered in the test host that calls `next(app)` first and then maps its endpoints, so they run inside the application's logging middleware, exception handler, and status-code pages.
  - **Failure injection** for "Failure leaves nothing behind": a test `DbCommandInterceptor` that throws when the command inserts into `PremiumMovements`, so the failure happens inside the database transaction.
  - **Configuration changes** ("Existing quotes are not re-evaluated"): a second `WebApplicationFactory` with a different `QuoteReview` configuration, pointed at the same test database.
  - Timestamps are compared as parsed instants, not as strings.
  - Log entries are captured with `FakeLogCollector` (`Microsoft.Extensions.Diagnostics.Testing`), including their scopes.
- **Frontend unit tests** (Angular's default runner) — error mapping, field-error display on the quote form, agent header interceptor.
- **Manual end-to-end smoke** — documented steps in the README; automated E2E is a stretch goal.
- Test names contain the spec scenario name so the reviewer agent can build the traceability matrix.
- Cross-cutting behavior (error handler, agent filter, logging) is first tested through test-only endpoints; each route-specific scenario is tested in the task group that builds that route.

### D12. Domain API (agreed before test-first work)
Signatures the rating tests (group 4) compile against:
```csharp
public enum BusinessType { Office, RetailShop, Restaurant, Workshop }
public static class Money        { public static decimal Round(decimal amount); }        // half away from zero, 2 dp
public static class PremiumCalculator { public static decimal AnnualPremium(BusinessType type, decimal insuredValue); }
public readonly record struct PolicyTerm(DateOnly Start, DateOnly End)
{
    public static PolicyTerm FromStart(DateOnly start);   // 29 Feb rule (A07)
    public int Days { get; }                              // inclusive (A05)
    public bool Contains(DateOnly date);
    public int DaysRemaining(DateOnly effectiveDate);     // inclusive of effectiveDate (A06)
}
public static class ProRata { public static decimal Amount(decimal annualAmount, int daysRemaining, int termDays); }
public static class QuoteReviewPolicy
{
    public static IReadOnlyList<ReviewReason> Evaluate(BusinessType type, decimal insuredValue, QuoteReviewOptions options);
}
public sealed record ReviewReason(string Code, string Message);
```
For the aggregates (`Quote`, `Policy`) in groups 5–7, `test-writer` proposes the method signatures in the first test file of the group (for example `policy.Endorse(newInsuredValue, effectiveDate, today, agent, reason, recordedAt)`), and `backend-dev` implements them as written. Changing a proposed signature needs the human's agreement.

### D13. Observability — logging middleware, error logging, health checks (ADR-006)
**Pipeline order** in `Program.cs`:
1. `RequestLoggingMiddleware` (custom, outermost).
   - Opens a logging scope with `Agent` (trimmed `X-Agent-Name`, at most 100 characters, absent if missing). `TraceId` comes from the logging framework's built-in activity scope (`ActivityTrackingOptions`, on by default in `WebApplication.CreateBuilder`), the same 32-hex value as the response `traceId` (D3).
   - Times the request with `TimeProvider`.
   - In a `finally` block, writes one Information entry `HTTP {Method} {Route} responded {StatusCode} in {ElapsedMs} ms` with `RouteValues` (quote or policy number), `Location` (on 201), and `ErrorCode` (from `HttpContext.Items`, set by the Problem Details writer).
   - The exception handler clears the endpoint and route values before handling, so for `Route` and `RouteValues` the middleware falls back to `IExceptionHandlerFeature.Endpoint` and `.RouteValues`; `unmatched` only when no endpoint matched at all.
   - Requests to `/health/*` are not logged, to keep healthcheck polling out of the logs.
2. `UseExceptionHandler` with the global `IExceptionHandler` (D3): unexpected exceptions logged at Error with the exception; business-rule (422) and conflict (409) rejections at Information with `code`. .NET 10 does not log exceptions that a handler reports as handled, so the handler must log them.
3. `UseStatusCodePages` (D3): empty 404 and 405 responses become Problem Details.
4. Routing and endpoints, with the agent and validation endpoint filters writing 400s through the same Problem Details writer.

**Health endpoints:** `GET /health/live` (process up, no dependencies) and `GET /health/ready` (database reachable, `AddDbContextCheck`). Compose uses `/health/ready` for the `api` healthcheck.

**Rules:**
- Never logged: request or response bodies, query strings, headers other than `X-Agent-Name`.
- Log levels in `appsettings.json`: `Microsoft.AspNetCore` Warning (the middleware replaces the framework request logs); `Microsoft.EntityFrameworkCore.Database.Command` and `Microsoft.EntityFrameworkCore.Update` None (EF would otherwise log every command at Information and failed saves, including expected unique violations, at Error; the exception handler logs every exception instead). Sensitive-data logging is never enabled.
- Output: built-in JSON console formatter (`IncludeScopes`, UTC timestamps), one JSON object per line on stdout, read with `docker compose logs api`.
- Code uses `ILogger<T>` only.

*Alternatives:* logging in each endpoint, the built-in `HttpLogging` middleware, Serilog, and OpenTelemetry (the production next step). See ADR-006.

## Risks / Trade-offs

- [Time zone ids differ by OS (IANA vs Windows)] → `FindSystemTimeZoneById("Europe/Madrid")` resolves on Windows through ICU and on Linux from the system data; covered by a startup check.
- [Reviewers need Docker] → stated first in the README; `docker compose up --build` is the only command needed (ADR-002).
- [The API image lacks time zone data] → use the default (Ubuntu) `aspnet:10.0` tag, not Alpine or chiseled; the startup check fails fast.
- [The database is not ready when the API starts] → `db` healthcheck over TCP, `api` waits for it and restarts on failure (D2).
- [Integration tests need Docker and run slower] → one container per run, a cheap template copy per test (D11).
- [Money round trip] → integration tests check exact amounts after storing and reading back.
- [Derived statuses depend on "today"] → one `BusinessClock` used everywhere, pinned in tests.
- [Exceptions for business rules] → confined to the domain boundary and mapped in one handler; documented in ADR-003.
- [Parallel frontend and backend work may drift] → the OpenAPI file is frozen during implementation; changes to it need a spec update first.
- [Migrations at startup with several API instances would race] → acceptable with one instance; in production, migrations run as a separate deployment step (ADR-002).
- Accepted cuts, recorded in the README: no automatic retries (D2); retried `POST /api/quotes` can create a duplicate quote (no `Idempotency-Key`); concurrency detects overlapping requests only, not edits from a stale screen (D6).

## Migration Plan

Not applicable (greenfield). The database is created by migrations on startup; `docker compose down -v` resets the data. A small demo seed (a few quotes and policies, one pending review) is loaded only when `Seed:Enabled` is true and the database is empty (D2).
