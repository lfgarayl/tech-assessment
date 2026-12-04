# Tasks

How to read this list:
- **Owner** is the Claude Code subagent (`.claude/agents/`) or the main session. The human reviews and commits after every group.
- **Tests first:** in each backend group, `test-writer` writes the tests for the named scenarios (red), then `backend-dev` makes them pass (green). Test names contain the scenario name. In the frontend track, `frontend-dev` writes each component's tests from the scenarios before the component itself (one agent instead of two, to save cost on UI work).
- **Parallel tracks:** after group 1, **Track A (backend, groups 2–8)** and **Track B (frontend, groups 9–11)** run in separate git worktrees. They share only the frozen contract `prueba/especificacion/contract/openapi.yaml`. Group 12 joins them; to avoid merge conflicts, only Track A edits `prueba/compose.yaml`, and the `web` service is added to it in 12.2.
- A scenario is tested in the group that builds the route it calls; cross-cutting behavior is first tested through test-only endpoints (design.md D11).

## 1. Architecture records — owner: main session (Opus)

- [x] 1.1 Write ADR-002 (PostgreSQL + EF Core, Docker Compose), ADR-003 (Problem Details and error codes), ADR-004 (money, rounding, time), ADR-005 (append-only premium ledger) in `prueba/especificacion/adr/`; verify each matches design.md D2–D5 and lists rejected alternatives
- [x] 1.2 Lint the contract (`npx @redocly/cli lint prueba/especificacion/contract/openapi.yaml`) and verify it reports no errors
- [x] 1.3 Write ADR-006 (request logging and error observability through middleware); verify it matches design.md D13 and lists rejected alternatives

## 2. Backend scaffold — owner: backend-dev (Sonnet) · Track A

- [x] 2.1 Create `Northgate.slnx` with `Northgate.Domain`, `Northgate.Api` (in `prueba/src/backend/`) and `Northgate.Domain.Tests`, `Northgate.Api.Tests` (in `prueba/tests/`), target .NET 10; verify `dotnet build` succeeds
- [x] 2.2 Add packages: Npgsql.EntityFrameworkCore.PostgreSQL, EF Core Design, FluentValidation, Microsoft.Extensions.TimeProvider.Testing, Microsoft.AspNetCore.Mvc.Testing, Testcontainers.PostgreSql, Microsoft.Extensions.Diagnostics.Testing, Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore, xUnit; verify `dotnet test` runs with 0 tests and exit code 0
- [x] 2.3 Wire the composition root (design.md D2, D3, D13): `TimeProvider`, `BusinessClock` (Europe/Madrid) with its startup check, DbContext on PostgreSQL with the connection string `ConnectionStrings:Northgate` (no retrying execution strategy) and migrations applied at startup, `Seed:Enabled` setting (false in `appsettings.json`, true in `appsettings.Development.json`), `RouteHandlerOptions.ThrowOnBadRequest = true`, `AddProblemDetails`, enum-as-string JSON, JSON console logging with the category levels of D13, health endpoints `/health/live` and `/health/ready`, port 5080, no CORS; verify the API starts against `docker compose up db`, responds on `http://localhost:5080`, and `/health/ready` returns 200
- [x] 2.4 Containers (design.md D2): `prueba/src/backend/Dockerfile` (SDK build stage, runtime `mcr.microsoft.com/dotnet/aspnet:10.0` default tag, not Alpine or chiseled, `curl` installed) and `prueba/compose.yaml` with `db` (`postgres:18`, volume at `/var/lib/postgresql`, healthcheck `pg_isready -h 127.0.0.1`, development-only password) and `api` (`ASPNETCORE_ENVIRONMENT=Production`, `Seed__Enabled=true`, starts when `db` is healthy, `restart: on-failure`, healthcheck on `/health/ready`); verify `docker compose up --build db api` from a clean state reports `api` healthy and the API responds on `http://localhost:5080`, and `docker compose down -v` resets the data
- [x] 2.5 Integration test fixture (design.md D11): Testcontainers `postgres:18`, one container per run, migrated template database, fresh database per test via `CREATE DATABASE ... TEMPLATE`, `WebApplicationFactory` in environment `Testing` with `Seed:Enabled` false and `FakeTimeProvider`, test-only endpoints mapped by an `IStartupFilter` after `next(app)`, `FakeLogCollector` registered; verify one smoke test gets two isolated, empty databases in two tests and a test-only endpoint runs inside the exception handler

## 3. API cross-cutting behavior — owners: test-writer → backend-dev · Track A

- [x] 3.1 test-writer: integration tests using **test-only endpoints** for: `api-errors` "One error format" (validation and business-rule shapes), "Unknown route", "Wrong content type", "Malformed JSON", "Unparseable date", "Unexpected error hides internals", "Codes are stable"; `premium-ledger` agent header rules (missing, blank, too long, reads need no header) and the order of 400 checks (design.md D3); `quote-review` "Current rule readable"; `api-errors` "Requests and errors are logged" (all four scenarios, including the route pattern on a 422 raised as an exception); verify they compile and fail
- [x] 3.2 backend-dev: Problem Details writer, global exception handler (`BusinessRuleException`, `NotFoundException`, `BadHttpRequestException` with inner `JsonException` path, concurrency and inner `PostgresException` 23505), `UseStatusCodePages` for 404/405, FluentValidation → VALIDATION_FAILED with the field-code table, `X-Agent-Name` endpoint filter, `traceId` from `Activity.TraceId`, `RequestLoggingMiddleware` with the route fallback, all in the pipeline order of design.md D13; verify the 3.1 tests pass
- [x] 3.3 backend-dev: `GET /api/reference` from domain constants and `QuoteReview` options; verify "Current rule readable" passes

## 4. Rating domain — owners: test-writer → backend-dev · Track A

- [x] 4.1 test-writer: unit tests for every `premium-rating` scenario against the signatures in design.md D12; verify they compile against stubs and fail
- [x] 4.2 backend-dev: implement `Money.Round`, `PremiumCalculator`, `PolicyTerm` (29 February rule), `ProRata` in `Northgate.Domain`; verify all 4.1 tests pass and the domain project has no infrastructure references

## 5. Quotes and review — owners: test-writer → backend-dev · Track A

- [x] 5.1 test-writer: tests for all `quote-management` scenarios, all `quote-review` scenarios except "Current rule readable" (done in 3.1), the `api-errors` field-code scenarios that use the quote form, "Unknown quote on review decision", and "Concurrent creations get distinct numbers"; domain rules as unit tests (proposing `Quote` signatures per D12), HTTP behavior as integration tests with `FakeTimeProvider`; verify they fail
- [x] 5.2 backend-dev: `Quotes` and `NumberSequences` tables + migration, numbering by Madrid creation year with the atomic upsert of design.md D6 inside an explicit transaction, nullable request value fields, validators registered in DI (FluentValidation 12 core has no DI extension: add `FluentValidation.DependencyInjectionExtensions` 12.x or register each `IValidator<T>` explicitly), derived quote status, review evaluation storing `{code, message}`, `IOptions<QuoteReviewOptions>` with `ValidateOnStart`; verify the domain tests from 5.1 pass
- [x] 5.3 backend-dev: endpoints create / list / get / approve / reject with validators, four-eyes check, and `Version` concurrency token; verify all 5.1 tests pass, including "Concurrent decisions"

## 6. Issue and premium ledger — owners: test-writer → backend-dev · Track A

- [x] 6.1 test-writer: tests for all `policy-issuance` scenarios, `api-errors` "Business-rule error shape" and "Unknown quote on issue", and the `premium-ledger` scenarios on record content and append-only (including direct SQL UPDATE, DELETE, and TRUNCATE against the triggers, and "Missing header" on issue); verify they fail
- [x] 6.2 backend-dev: `Policies` (with `BusinessNameSearch`), `PolicyVersions`, `PremiumMovements` tables, unique index on `Policies.QuoteId`, concurrency tokens, policy-number allocation as in design.md D6, append-only PL/pgSQL triggers (SQL in design.md D5) in a migration with a matching `Down`; verify the trigger tests pass
- [x] 6.3 backend-dev: `POST /api/policies` with status-based error mapping and one-transaction write; verify all 6.1 tests pass, including "Concurrent issue"

## 7. Endorsement and cancellation — owners: test-writer → backend-dev · Track A

- [x] 7.1 test-writer: tests for all `policy-endorsement` and `policy-cancellation` scenarios (including "Concurrent changes to a policy"), `premium-ledger` "Failure leaves nothing behind" and "Blank header" on cancellation, `api-errors` "Unknown policy"; inject the movement failure with a test `DbCommandInterceptor` (design.md D11); verify they fail
- [x] 7.2 backend-dev: domain operations for endorsement (new version, pro-rata movement, sequence and range checks, NO_CHANGE) and cancellation (refund, status, movement on the version in force); verify the domain tests from 7.1 pass
- [x] 7.3 backend-dev: endpoints `POST .../endorsements` and `POST .../cancellation` with validators, rule order, and `Policies.Version` incremented on every change; verify all 7.1 tests pass

## 8. History and search — owners: test-writer → backend-dev · Track A

- [x] 8.1 test-writer: tests for all `policy-history` and `policy-search` scenarios, `premium-ledger` "Read requests do not need it", `api-errors` "Malformed number in the path", "Malformed number in a query parameter", and "Page size too large"; verify they fail
- [x] 8.2 backend-dev: `GET /api/policies/{policyNumber}` (versions, movements, premium in force, net premium; the endpoint was added early in group 7 because the 7.1 tests read the policy back — 8.2 verifies it against the 8.1 tests) and `GET /api/policies` (query on `BusinessNameSearch`, derived-status filter, pagination, ordering by `IssuedAt DESC, Id DESC`); verify all 8.1 tests pass
- [x] 8.3 backend-dev: Demo seed loaded when `Seed:Enabled` is true and the database is empty: quotes (one PendingReview) and policies in each status. Expired and past policies are written **directly to the database**, bypassing domain rules (backdated issue is forbidden) but still inserting movements through the append-only table; verify a fresh start shows Active, Cancelled, and Expired policies via `GET /api/policies`

## 9. Frontend foundation — owner: frontend-dev (Sonnet) · Track B (parallel with Track A)

- [x] 9.1 Create the Angular 21 app in `prueba/src/frontend/` (standalone, routing, strict mode), dev proxy `/api` → `http://localhost:5080`; verify `npm run build` and `npm test` succeed
- [x] 9.2 Generate API types from the contract with `openapi-typescript` into `src/app/api/schema.ts` with an npm script; verify the script regenerates the file without diffs
- [x] 9.3 App shell: top bar with agent name (localStorage), navigation, notice area; `X-Agent-Name` interceptor; tests first: writes carry the header, reads work without it, write buttons are disabled until a name is set; verify tests pass
- [x] 9.4 Error handling: parse Problem Details into `ApiError`, messages mapped from code (QUOTE_EXPIRED, QUOTE_START_DATE_PASSED, SELF_APPROVAL_NOT_ALLOWED, CONFLICT, and the rest of the catalogue), fallback to `detail`, network failure, field errors copied onto form controls; tests first for every frontend scenario in `api-errors`; verify tests pass
- [x] 9.5 Container for the frontend (design.md D2): `prueba/src/frontend/Dockerfile` (Node 24 build stage, then nginx) and `nginx.conf` (serve the built app, fallback to `index.html` for client routes, forward `/api/` to `http://api:5080`); do not edit `prueba/compose.yaml` (see 12.2); verify `docker build` succeeds and the container serves the app on port 80

## 10. Frontend quotes — owner: frontend-dev · Track B

- [x] 10.1 New quote form (business types from `/api/reference`), a panel explaining the **current review rule** from `/api/reference`, result panel with premium, validity, status, review reasons; tests first: API field errors appear at the fields and the rule panel shows the configured thresholds; verify tests pass
- [x] 10.2 Quote list with status filter and pagination (review queue), quote detail with Issue / Approve / Reject (reason dialog) shown according to status; tests first for which actions appear per status; verify tests pass
- [x] 10.3 After Issue, navigate to the new policy detail; on 409 reload the quote; verify with component tests using a mocked service

## 11. Frontend policies — owner: frontend-dev · Track B

- [x] 11.1 Policy search page: query box, status filter, paginated table; tests first: changing filters calls the service with the right parameters; verify tests pass
- [x] 11.2 Policy detail: summary (status, term, insured value, premium in force, net premium charged), versions table, movements table (type, effective date, signed amount, agent, time, reason); tests first: renders a policy with two versions and three movements; verify tests pass
- [x] 11.3 Endorsement and cancellation forms on the detail page (hidden when not Active), refreshing the detail on success, showing API errors, reloading on 409; tests first for success refresh and a POLICY_NOT_ACTIVE notice; verify tests pass

## 12. Integration and independent review — owners: checker (Haiku), spec-reviewer (Opus), main session

- [x] 12.1 checker: with Docker running, run all backend and frontend tests and `openspec validate --all --strict`; grep for `DateTime.Now`, `DateTime.UtcNow`, `double`/`float` money; verify all PASS
- [x] 12.2 Add the `web` service (port 4200, built from `prueba/src/frontend/Dockerfile`, starts when `api` is healthy) to `prueba/compose.yaml`; run `docker compose up --build` from a clean clone following the README steps; walk through quote → review → issue → endorse → cancel → history → search; verify each step against the scenarios and record the result
  - Result (2026-12-04, commit 78ebc83): fresh clone, `docker compose up --build` on an empty database, all three containers healthy; `tests/e2e/walkthrough.mjs` 24/24 through nginx on port 4200. Browser walkthrough by the human found B1 (notice off-screen, fixed) and U5–U7 (implemented); after those fixes the human confirmed the browser walkthrough; see `../../../implementation-findings.md`
- [x] 12.3 spec-reviewer (fresh context, spec + diff only): traceability matrix requirement → scenario → test → code, findings ranked by severity; verify every blocker and major finding is fixed or explicitly accepted in the README
- [x] 12.4 Main session: fill every README section (AI tools, spec summary, decisions, discarded options, corrections from `ai-log.md`, how to run, observations and cuts); verify no section still says "(your answer)"

## Workflow follow-up

- Archive the change (`openspec archive northgate-policy-admin`) after group 12 is reviewed, so `openspec/specs/` holds the final specification.
- Verify `openspec validate --all --strict` passes after archiving.
