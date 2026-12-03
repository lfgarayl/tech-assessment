# Design

## Context

Greenfield: `prueba/src/backend/`, `prueba/src/frontend/`, and `prueba/tests/` are empty. Motivation and scope: see `proposal.md`. Behavior: see `specs/`. Toolchain available: .NET 10 SDK, Node 24, Angular 21 (chosen for the broadest Node support on reviewers' machines). A reviewer must be able to run backend and frontend together from a clean checkout with no extra infrastructure.

## Goals / Non-Goals

**Goals:**
- One rating and pro-rata implementation, in a pure domain library, covered by the spec scenarios as tests.
- The contract in `../../../contract/openapi.yaml` is the single interface between frontend and backend, so both can be built in parallel.
- Every spec scenario maps to at least one automated test whose name contains the scenario name.

**Non-Goals:**
- Production hosting, observability, authentication.
- A generic rules engine for rating or review: rates are code constants from the statement; review thresholds are configuration.
- Offline support or optimistic UI in the frontend.

## Decisions

### D1. Solution structure — modular monolith (ADR-001)
```
prueba/src/backend/
  Northgate.slnx
  Northgate.Domain/        rating, term, pro-rata, quote and policy rules; no infrastructure references
  Northgate.Api/           Minimal API endpoints grouped by feature (Quotes, Policies, Reference),
                           EF Core DbContext + migrations, error handling, composition root
prueba/tests/
  Northgate.Domain.Tests/  xUnit, pure unit tests of the domain
  Northgate.Api.Tests/     xUnit + WebApplicationFactory integration tests over HTTP
  frontend/                (frontend unit tests live next to the code, see D12)
```
Two backend projects, not four: the Domain project keeps business rules testable without infrastructure; a separate Application/Infrastructure split would add ceremony without value at this size. *Alternative:* full Clean Architecture layering — rejected in ADR-001.

Mapping to the ADR-001 modules: `Northgate.Domain` has one folder per module (`Rating`, `Quotes`, `Policies`, `Movements`). The API's endpoint groups follow the URL resources: `Quotes` (Quotes module, including review), `Policies` (Policies, Movements, and the Search read side), and `Reference` (Rating constants and review options).

### D2. Persistence — SQLite with EF Core (ADR-002)
A file database (`northgate.db`) created by EF Core migrations at startup. It runs with no installation, supports transactions, unique indexes, and triggers (needed for D5 and A21). *Alternatives:* SQL Server LocalDB or a container (realistic but adds setup for the reviewer); EF InMemory provider (no constraints, transactions, or triggers — tests would give false confidence). Switching to SQL Server or PostgreSQL later is a provider change.

### D3. Errors — RFC 9457 Problem Details with stable codes (ADR-003)
- Request validation with FluentValidation; each rule declares the field error code from the table in `specs/api-errors` (REQUIRED, OUT_OF_RANGE, …). Failures become 400 VALIDATION_FAILED with `errors` keyed by JSON field name.
- Binding must not swallow field errors: `businessType` and `status` are bound as strings and checked by the validator (INVALID_VALUE), because an unknown enum value would otherwise fail the whole body. A `JsonException` that carries a property path (for example an unparseable date at `$.startDate`) becomes a field error INVALID_FORMAT on that field; a body that is not JSON at all becomes VALIDATION_FAILED without `errors`.
- Path numbers that do not match the number pattern are treated as unknown: 404 NOT_FOUND.
- Domain rule violations throw a single `BusinessRuleException(code, detail)`; a global `IExceptionHandler` maps it to 422, `NotFoundException` to 404, `DbUpdateConcurrencyException` and unique-index violations to 409, anything else to 500 INTERNAL_ERROR without internals.
- `traceId` comes from the current `Activity`.
*Alternative:* a Result type instead of exceptions — cleaner control flow, but more code per endpoint for the time box. Exceptions are confined to the domain boundary and mapped in one place.

### D4. Money, rounding, and time (ADR-004)
- `decimal` everywhere; one `Money.Round(decimal)` helper using `MidpointRounding.AwayFromZero`, called only at the end of each calculation (A01, A02).
- "Today" comes from one `BusinessClock` service: `TimeProvider.GetUtcNow()` converted to the `Europe/Madrid` time zone, returned as `DateOnly` (A11). Timestamps (`recordedAt`) are UTC from the same `TimeProvider`.
- Tests use `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing) to pin "today" to the scenario's date.
- Term end: `start.AddYears(1).AddDays(-1)`, except a 29 February start, which ends on 28 February of the next year (A07). Term days = `end.DayNumber − start.DayNumber + 1`.
- SQLite stores `decimal` as TEXT through EF Core; no money is summed or ordered in SQL. Net premium is summed in memory from a policy's movements (a handful of rows).

### D5. Premium ledger is append-only (ADR-005)
- `PremiumMovements` table: no update or delete paths in code; the entity exposes no setters after construction.
- SQLite triggers `BEFORE UPDATE` and `BEFORE DELETE` on `PremiumMovements` that `RAISE(ABORT, 'premium movements are append-only')`, created in a migration.
- Every write that produces a movement runs in one EF Core transaction (`SaveChanges` once per request).
*Alternative:* event sourcing of the policy — fits NFR1 naturally but adds projections and rebuild logic; rejected for the time box, noted as a future option.

### D6. Data model
| Table | Key columns |
|---|---|
| `Quotes` | Id, QuoteNumber (unique), BusinessName, BusinessType, InsuredValue, StartDate, AnnualPremium, CreatedOn, CreatedAt, CreatedBy, ReviewRequired, ReviewReasons (JSON list of `{code, message}` with the message rendered at creation, so later configuration changes never alter it), ReviewOutcome, ReviewedBy, ReviewedAt, ReviewReason, Version (concurrency token) |
| `Policies` | Id, PolicyNumber (unique), QuoteId (**unique**, A21), BusinessName, BusinessNameSearch (upper-case invariant copy for case-insensitive search), BusinessType, TermStart, TermEnd, IsCancelled, CancellationEffectiveDate, IssuedAt, IssuedBy, Version (concurrency token) |
| `PolicyVersions` | Id, PolicyId, VersionNumber (unique per policy), EffectiveDate, InsuredValue, AnnualPremium, RecordedAt, RecordedBy |
| `PremiumMovements` | Id, PolicyId, VersionNumber, Type, EffectiveDate, Amount, RecordedAt, RecordedBy, Reason — append-only (D5) |
| `NumberSequences` | Prefix + Year (key), LastValue — next quote/policy number, incremented in the same transaction |

Statuses are derived, not stored: quote status from (policy exists, review outcome, today vs CreatedOn + 30, review required); policy status from (IsCancelled, today vs TermEnd). Search filters by status translate to the same conditions in the query.

Concurrency: an integer `Version` column on `Quotes` and `Policies` configured as an EF concurrency token. **Every** change increments it: a review decision or issue on the quote; an endorsement or cancellation on the policy, even though an endorsement otherwise only inserts `PolicyVersions` and `PremiumMovements` rows. A stale write raises `DbUpdateConcurrencyException` → 409. The unique index on `Policies.QuoteId` guarantees at most one policy per quote even if two requests pass the status check at once.

Search: SQLite's `LIKE`/`NOCASE` folds only ASCII letters, so "CAFÉ" would not match "Café". `BusinessNameSearch` stores `ToUpperInvariant()` of the trimmed name when the policy is written; the query is upper-cased the same way and matched with `instr`/`LIKE` on that column. Accent-insensitive matching is out of scope.

### D7. Review rule configuration (R07)
`appsettings.json`:
```json
"QuoteReview": {
  "GeneralThreshold": 1000000.00,
  "HazardousTrades": [ "Restaurant", "Workshop" ],
  "HazardousThreshold": 750000.00
}
```
Bound with `IOptionsMonitor<QuoteReviewOptions>` and validated at startup. The rule is evaluated once when a quote is created and the resulting reason codes are stored on the quote, so later configuration changes never alter existing quotes. To change the rule: edit the values (or set environment variables such as `QuoteReview__GeneralThreshold=800000`), and restart or rely on configuration reload. `GET /api/reference` exposes the current values so the UI can explain the rule. Adding a new kind of condition (for example by postcode) is a code change: a new reason code and a new check in the domain's review policy.

### D8. API style
Minimal APIs, one endpoint group per feature (`/api/quotes`, `/api/policies`, `/api/reference`), matching the vertical slices of ADR-001. The `X-Agent-Name` header is checked by an endpoint filter on write endpoints (400 AGENT_REQUIRED). Enums are serialized as strings. CORS allows `http://localhost:4200` for development; the Angular dev server also proxies `/api` to the API so the browser sees one origin.

### D9. Contract summary
Full contract: `prueba/especificacion/contract/openapi.yaml`.

| Method | Path | Purpose | Success |
|---|---|---|---|
| GET | `/api/reference` | Business types and rates, rating constants, current review rule | 200 |
| POST | `/api/quotes` | Create and price a quote (R01, R07) | 201 Quote |
| GET | `/api/quotes?status&page&pageSize` | List quotes, e.g. the review queue | 200 QuotePage |
| GET | `/api/quotes/{quoteNumber}` | Read a quote | 200 Quote |
| POST | `/api/quotes/{quoteNumber}/approve` | Approve review `{ reason }` | 200 Quote |
| POST | `/api/quotes/{quoteNumber}/reject` | Reject review `{ reason }` | 200 Quote |
| POST | `/api/policies` | Issue `{ quoteNumber }` (R02) | 201 PolicyDetail |
| GET | `/api/policies?query&status&page&pageSize` | Search (R06) | 200 PolicyPage |
| GET | `/api/policies/{policyNumber}` | Detail, versions, movements (R05) | 200 PolicyDetail |
| POST | `/api/policies/{policyNumber}/endorsements` | `{ newInsuredValue, effectiveDate, reason }` (R03) | 201 PolicyDetail |
| POST | `/api/policies/{policyNumber}/cancellation` | `{ effectiveDate, reason }` (R04) | 201 PolicyDetail |

Errors on every endpoint: `application/problem+json` as specified in `specs/api-errors`.

### D10. Frontend structure (Angular 21)
- Standalone components, signals for state, reactive forms, lazy-loaded feature routes:
  - `/quotes/new` — quote form; result shows premium, validity, review status and reasons.
  - `/quotes` — quote list with a "Pending review" filter (the review queue).
  - `/quotes/:quoteNumber` — quote detail with Issue / Approve / Reject actions as allowed by status.
  - `/policies` — search with status filter and pagination.
  - `/policies/:policyNumber` — detail: summary, versions, movements, endorsement and cancellation forms.
- API types generated from the OpenAPI file with `openapi-typescript` (types only, no runtime client and no Java dependency); thin hand-written services per feature use `HttpClient`.
- An HTTP interceptor adds `X-Agent-Name` from the agent name entered in the top bar (kept in `localStorage`; Write actions are disabled until it is set).
- Error handling: an `ApiError` model parsed from Problem Details; a form helper copies field errors onto the matching form controls; a notice service shows business and server errors, with messages mapped from `code` (fallback to `detail`). The frontend never calculates premiums.

### D11. Testing strategy
- **Domain unit tests** — every premium-rating scenario and the domain rules of the other capabilities, data-driven where the spec gives several values.
- **API integration tests** — `WebApplicationFactory` with a SQLite in-memory connection held open per test and `FakeTimeProvider`; one test per HTTP-observable scenario (status codes, error codes, payloads, triggers, concurrency).
- **Frontend unit tests** (Angular's default runner) — error mapping, field-error display on the quote form, agent header interceptor.
- **Manual end-to-end smoke** — documented steps in the README; automated E2E is a stretch goal.
- Test names contain the spec scenario name so the reviewer agent can build the traceability matrix.
- Cross-cutting behavior (error handler, agent filter) is first tested through test-only endpoints registered in the test host; each route-specific scenario is tested in the task group that builds that route.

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

## Risks / Trade-offs

- [Time zone ids differ by OS (IANA vs Windows)] → use `TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")`, which .NET resolves on Windows through ICU; covered by a startup check.
- [SQLite has limited write concurrency] → acceptable for an agent back office; ADR-002 records the switch path to SQL Server or PostgreSQL.
- [Decimal stored as TEXT in SQLite] → no SQL sums or money ordering (D4); integration tests check exact amounts after a round trip.
- [Derived statuses depend on "today"] → one `BusinessClock` used everywhere, pinned in tests.
- [Exceptions for business rules] → confined to the domain boundary and mapped in one handler; documented in ADR-003.
- [Parallel frontend and backend work may drift] → the OpenAPI file is frozen during implementation; changes to it need a spec update first.

## Migration Plan

Not applicable (greenfield). The database is created by migrations on startup; deleting `northgate.db` resets the data. A small development seed (a few quotes and policies, one pending review) is loaded only when the database is empty and the environment is Development.
