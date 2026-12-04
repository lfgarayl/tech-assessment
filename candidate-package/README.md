# Technical Assessment — Submission

This repository is your submission. Fill in this README, the questionnaire answers, and the technical exercise, then send us the repository URL.

## Before you start

- **The repository will be public.** Do not include any confidential information, in particular nothing that belongs to your current or previous employers.
- **Do not include your CV** or personal data (phone, address, national ID). Your CV is sent to us separately.
- **AI use.** The questionnaire is solved individually and without AI tools. The technical exercise requires AI tools, working from a specification. Declare what you used in the sections below.
- You are responsible for everything you deliver. In the interview you will be asked to explain it.

## What to deliver and where

| Part | Where | Indicative time |
|------|-------|-----------------|
| Questionnaire (16 scenarios) | Answers go in `cuestionario/respuestas.md`; the scenarios are in `cuestionario/PREGUNTAS.md` | 2-3 hours |
| Technical exercise | Statement in `prueba/ENUNCIADO.md`; your specification in `prueba/especificacion/`, backend code in `prueba/src/backend/`, frontend code in `prueba/src/frontend/`, tests in `prueba/tests/` | about 4 hours |
| This README | Complete every section below | included above |
| **Total** | | **about 6-7 hours** |

Use your own pace: commit as you work. Your commit history is part of what we read.

---

## AI tools used

List every AI tool you used (name, model or version if known) and for what: specification, code, tests, questionnaire, review.

| Tool | Model | Used for |
|---|---|---|
| Claude Code (VS Code extension), main session | Claude Opus 5.5 | Planning, specification (OpenSpec proposal, specs, design, contract), ADRs, splitting work into task groups, reviewing every subagent's output against the spec, small fixes, this README |
| Claude Code subagent `spec-reviewer` | Claude Opus 5.5 | Independent, read-only review in a fresh context: of the specification, of the design and ADRs (including ADR length), and of the final code against the spec (traceability matrix) |
| Claude Code subagent `test-writer` | Claude Sonnet 5.5 | Tests written from the spec scenarios **before** the implementation, with scenario names in test names |
| Claude Code subagents `backend-dev`, `frontend-dev` | Claude Sonnet 5.5 | Backend and frontend implementation, one task group at a time, until the tests pass |
| Claude Code subagent `checker` | Claude Haiku 5.5 | Mechanical checks: build, test runs, spec validation, banned-API greps, `npm audit` |

Non-AI tools: OpenSpec CLI (spec-driven workflow, `openspec validate --all --strict`), Redocly CLI (contract lint), `openapi-typescript` (frontend types generated from the contract).

**Questionnaire:** no AI tools. The agents were instructed (in `CLAUDE.md` and in every prompt) never to read or touch `cuestionario/`.

**How the work was organized.** Spec first, then a frozen OpenAPI contract, then two parallel tracks: the backend (test-first per task group) and the frontend (against the contract, in a separate git worktree). Every task group ended with an independent `checker` run, a review by the main session against the spec, and a human review and commit. The agent definitions are in `.claude/agents/`, the working rules in `CLAUDE.md`, and the full log in [`ai-log.md`](ai-log.md).

## Specification summary

Summarize your specification for the technical exercise: scope, the main requirements, and the assumptions you made.

The specification is an OpenSpec change in `prueba/especificacion/openspec/changes/northgate-policy-admin/`: `proposal.md` (scope and assumptions A01–A25), `specs/` (requirements with WHEN/THEN scenarios), `design.md`, `tasks.md`. The REST contract is `prueba/especificacion/contract/openapi.yaml` and the decisions are in `prueba/especificacion/adr/` (ADR-001 to ADR-006).

**Scope:** R01–R07, NFR1 and NFR2 from the statement, in ten capabilities:

| Capability | What it covers |
|---|---|
| `premium-rating` | Rate per business type, 10% loading above 500,000.00, 150.00 minimum, 365/366-day terms, pro-rata |
| `quote-management` | Create, read and list quotes; yearly numbering `Q-YYYY-NNNNNN`; 30-day validity; derived status |
| `quote-review` (R07) | High-exposure quotes need a second agent's approval; the rule is configurable and visible in the UI |
| `policy-issuance` | Issue from an Open quote; the error follows the quote's status; at most one policy per quote |
| `policy-endorsement` | Change the insured value with a pro-rata movement; date range and sequence rules |
| `policy-cancellation` | Cancel with a pro-rata refund on the premium in force |
| `premium-ledger` (NFR1) | Who, when and why for every movement; append-only, enforced by the database; atomic writes |
| `policy-history` | Versions, movements, premium in force, net premium charged |
| `policy-search` | Number prefix or business-name substring, status filter, pagination |
| `api-errors` (NFR2) | RFC 9457 Problem Details with a stable `code`, field errors, logging with `traceId`; frontend messages |

**Main assumptions** (all 25 are in `proposal.md`):

- **Money and rounding:** rounded half away from zero to 2 decimals, once at the end of each calculation (A01–A03).
- **Term:** term days and days remaining count both ends. A start on 29 February ends on 28 February (A05–A07).
- **"Today":** the date in Europe/Madrid (A11). Numbers follow the Madrid year of creation or issue (A12).
- **Quotes:** valid while today ≤ created + 30 days. No backdated cover (A09, A10).
- **Policy status:** Active, Cancelled or Expired, derived and never stored as Expired. A cancellation takes effect in the record immediately (A14, A17).
- **Endorsements:** several per term. None earlier than the latest version. The same insured value is rejected, while the same premium is accepted with a 0.00 movement (A15, A16).
- **Acting agent:** the `X-Agent-Name` header, since there is no authentication (A18).
- **Review rule (R07):** a quote needs review above 1,000,000.00, or above 750,000.00 for Restaurant and Workshop. The thresholds and trades come from configuration. A second agent decides, with names compared ignoring case and spaces (A22, A23).
- **Concurrency:** a quote becomes at most one policy, and concurrent changes to a policy are detected (A21).
- **Errors:** 400, 404, 405, 409, 422 and 500 with stable codes (A24).
- **Logging:** structured logs carry the same `traceId` that agents see (A25).

**Out of scope:** authentication, payments and documents, renewals and reinstatement, editing quotes, localization, production operations.

## Decisions taken

The significant decisions you made, and why.

- **Modular monolith (ADR-001).** The `Northgate.Domain` project holds rating, terms, pro-rata, the `Quote` and `Policy` aggregates and their rules, and has no infrastructure references. `Northgate.Api` is organized by feature: Quotes, Policies, Reference. One deployable is enough for the scope, and issuing a policy stays one local transaction.
- **PostgreSQL with EF Core, all services in Docker Compose (ADR-002).** One engine in tests and at runtime: triggers, unique indexes, `numeric` money and real concurrency all behave the same. Integration tests use Testcontainers with a fresh database per test, cloned from a migrated template. The reviewer needs only Docker. This was the human's choice over the AI's first proposal (see Options discarded).
- **RFC 9457 Problem Details with a closed catalogue of stable codes (ADR-003).**
  - One writer and one global exception handler.
  - Framework errors (bad JSON, 404, 405, 415) go through the same format.
  - The frontend maps `code` to a message, falls back to `detail`, and puts field errors next to the fields.
  - Validation (400) always comes before business rules (422).
- **`decimal` money rounded once; an injected clock (ADR-004).** `Money.Round` is the only place that rounds. "Today" comes from a `BusinessClock` (Europe/Madrid) over an injected `TimeProvider`, so tests control the clock and never call `DateTime.Now`.
- **Append-only premium ledger enforced by the database (ADR-005).** PL/pgSQL triggers reject UPDATE, DELETE and TRUNCATE on `PremiumMovements`, and the code has no update or delete path. A change and its movement are saved in one transaction, so a failure leaves nothing behind.
- **Observability in middleware (ADR-006).** One structured log entry per request: method, route pattern, status, duration, agent, error code and `traceId`. Plus one Error entry per unexpected exception with the same `traceId` that the 500 response shows. Bodies, query strings and other headers are never logged.
- **Concurrency without locks.** An integer `Version` concurrency token on quotes and policies is bumped by every change. A unique index on `Policies.QuoteId` guarantees at most one policy per quote. Both conflicts become 409 CONFLICT in the central handler.
- **Derived status.** Quote and policy statuses are computed from dates and facts, never stored. The list filters translate the same rules to SQL. "Issued" comes from the existence of the policy.
- **Atomic numbering.** One `INSERT … ON CONFLICT … RETURNING` per number, inside the business transaction, so concurrent requests never share a number and a failed write doesn't use one up.
- **Frozen contract and two parallel tracks.** The frontend (Angular 21, standalone components, signals, reactive forms) was built against `openapi.yaml`, with types generated from it, at the same time as the backend.
- **Test-first and traceable.** Every spec scenario name appears in a test name. The final independent review traced every scenario to a test that asserts its expected result.
- **Human decisions during the work:**
  - Docker and PostgreSQL instead of SQLite: The need of having a product production ready and not usage of SQL Lite.
  - Logging in middleware: All logging is required, for traceability and Observability
  - A design-review mode for the reviewer agent: The design agent was a tool to match my expectations on the design and little instructions I Left
  - Four-eyes name comparison that ignores case and spaces
  - Status errors take precedence over the four-eyes check.

  The first three are in `ai-log.md` under "Decisions changed by the human"; the last two are in correction 15.

## Options discarded

What you considered and rejected, and the reason.

| Considered | Why rejected |
|---|---|
| **SQLite** (the AI's first proposal) | Zero setup, but one writer at a time, `decimal` stored as text, ASCII-only case folding, and table rebuilds that drop triggers. Tests would pass on an engine unlike production. The human chose PostgreSQL with Docker. |
| SQL Server in a container | Equally robust, but a much heavier image for reviewers' machines |
| EF Core InMemory | No transactions, unique indexes or triggers, so it couldn't verify A21 or NFR1 |
| SQLite in tests, PostgreSQL at runtime | Tests would not prove runtime behavior |
| Clean Architecture with CQRS layers; microservices | More ceremony than the scope needs. Microservices would turn issuing a policy into a distributed transaction. |
| Result type instead of exceptions for business rules | More code in every endpoint for the same behavior. One exception type is mapped in one place. |
| ASP.NET default `ValidationProblemDetails` only; a custom error envelope; 400 for every client error | No machine-readable codes, or non-standard, or the frontend couldn't tell "fix the form" from "not allowed now" |
| `double`, integer cents, banker's rounding, rounding at each step | Inexact, extra scaling, or results that contradict A01 and A02 |
| UTC date or server-local date as "today" | Wrong around midnight in Madrid, or dependent on where the server runs |
| Event sourcing; code-only enforcement; an audit table; soft delete | Too much for the time box, or the database wouldn't actually reject changes as the spec requires |
| Logging inside endpoints; `HttpLogging`; Serilog; OpenTelemetry | Duplicated and easy to forget, or missing the route pattern and error code, or extra dependencies. OpenTelemetry is the next step for production. |
| Database locks (`SELECT … FOR UPDATE`) for concurrent changes | Optimistic tokens are enough for A21 and keep requests independent |
| Exposing `Version` as ETag / If-Match | Detects stale screens too, but A21 only requires detecting overlapping requests. Recorded as a cut. |

## Corrections made to AI output

Concrete cases where AI-generated output was wrong, incomplete, or contradicted your specification, what you did about it, and how you detected it.

All 21 cases are in [`ai-log.md`](ai-log.md) with what, how it was detected, and what was done. The most significant:

| # | What the AI got wrong | How it was detected | What was done |
|---|---|---|---|
| 2 | The issue errors followed a fixed order, so a pending-review quote past its validity would *show* Expired but *fail* with QUOTE_REVIEW_REQUIRED | Cross-reading two specs | The issue error is now derived from the quote's status; scenario added |
| 4 | A rounding scenario named "No intermediate rounding" used values where early and late rounding give the same result, so it could never catch the bug; concurrent endorsements were not covered | Independent spec review (22 findings) | Scenario values replaced (2,475.05 vs a wrong 2,475.06); all findings applied |
| 6 | An ADR claimed triggers "hold for every role except the owner" | Rereading before handover | Corrected: triggers fire for every role; a non-owner role is the production control |
| 7 | ADR-003 said the `traceId` leads to the server log, but nothing in the spec made the server log anything | The human asked how traceability works | Logging specified (A25, ADR-006, a new requirement with 4 scenarios) |
| 9 | The design would have seeded every test database, returned empty 400s outside Development, logged error requests as "unmatched", allocated numbers with a race, and more (7 majors) | Independent design review | All findings applied before any code was written |
| 10 | Database host port 5432 clashed with a local PostgreSQL; the API container ran as root | A subagent hit the clash; main-session review | Port 5433; `USER $APP_UID` |
| 12 | Two frontend messages contradicted the spec (NO_CHANGE described the opposite of A16) | Review of the message table against the specs | Messages reworded |
| 15 | The four-eyes rule didn't say whether "Ana" and "ana" are the same agent, or which error wins | The test writer listed both as ambiguities | The human decided; spec and tests updated |
| 16 | Every test got its own database but connection pools were never released, so a full run hit PostgreSQL's connection limit | The test writer hit it | Pools released per test database |
| 17 | Group 7 tests depended on an endpoint planned for group 8; three tests moved the fake clock backwards | The implementer stopped and reported instead of working around it | Endpoint added early; tests fixed |
| 19 | Final review: logging untested on real routes, no 405 test, the frontend silent on some validation errors, design text out of date | Independent code review (0 blockers, 0 majors, 10 minors) | 8 fixed, 2 accepted as cuts (see Observations) |

The pattern: most errors were caught by **independent review in a fresh context** (spec, design, code), by **subagents told to stop and report instead of guessing**, and by the main session checking each claim against the spec before handing work to the human.

## How to run the tests

How to run the backend tests, the frontend tests, and any integration tests.

How to run the backend and the frontend **together**, step by step, from a clean checkout.

**Run the whole application (backend + frontend + database) from a clean checkout.** The only prerequisite is Docker (Docker Desktop with WSL2 on Windows), running.

```bash
git clone <repository-url>
cd <repository>/prueba        # the folder that contains compose.yaml
docker compose up --build     # first run downloads images and builds: a few minutes
```

- Frontend: <http://localhost:4200>. Set an agent name in the top bar before any write action. Approving a quote that needs review needs a *different* agent name from its creator.
- API: <http://localhost:5080> (for example `GET /api/reference`). Health: `/health/live`, `/health/ready`.
- PostgreSQL: host port 5433 (`NORTHGATE_DB_PORT` changes it).
- Startup order: `db` → `api` (applies migrations and loads a small demo data set: policies in each status and one quote waiting for review) → `web` (starts once the API is healthy).
- Reset all data: `docker compose down -v`.

**Backend tests** (unit and integration). Needs the .NET 10 SDK and Docker running, because the integration tests start PostgreSQL with Testcontainers.

```bash
cd prueba/src/backend
dotnet test Northgate.slnx    # Northgate.Domain.Tests: 92, Northgate.Api.Tests: 184
```

**Frontend tests.** Needs Node 24 or later.

```bash
cd prueba/src/frontend
npm ci
npm test -- --watch=false     # 74 tests (Vitest through the Angular test builder; don't run `npx vitest` directly)
```

**End-to-end walkthrough** of the running compose stack, going through the frontend container's proxy: quote → review → issue → endorse → cancel → history → search, plus error cases (24 steps). Needs Node 24 or later.

```bash
cd prueba
docker compose up -d --build
node tests/e2e/walkthrough.mjs
```

**Specification check** (needs the OpenSpec CLI): `cd prueba/especificacion && openspec validate --all --strict`.

**Development without containers for the API and frontend:**
1. Start only the database: `docker compose up -d db` from `prueba/`.
2. Run the API: `ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/backend/Northgate.Api`. It listens on port 5080, uses database port 5433, and has the demo seed on.
3. Run the frontend: `npm start` in `src/frontend`, which proxies `/api` to port 5080.

## Observations

Known limits of your solution, what you would do with more time, and anything else the reader should know.

**State at submission:**
- All tests pass: 92 domain, 184 API integration and 74 frontend tests.
- From a fresh clone, `docker compose up --build` starts all three containers on an empty database, and the scripted end-to-end walkthrough passes all 24 steps. The same flow was also walked through by hand in the browser.
- `openspec validate --all --strict` passes, and `npm audit` reports no runtime vulnerabilities.
- The final independent review found no blockers or majors. Its traceability matrix maps every requirement and scenario to tests and code.

**Points found outside the specification:** [`prueba/especificacion/implementation-findings.md`](prueba/especificacion/implementation-findings.md) lists everything implementation and manual testing turned up that the spec did not settle. That includes one bug found in the browser (a business-error notice could appear off-screen, now fixed), three UI improvements requested after the browser walkthrough (a start-page link, an explicit "Acting as" agent label, a thousands mask on money fields), the human's spec decisions, the open points implemented as chosen, and the proposals not built.

**Known limits, accepted deliberately:**
- **No idempotency key on `POST /api/quotes`:** a client retry after a network failure can create a duplicate quote. Issuing a policy is protected by the one-policy-per-quote index.
- **Concurrency detects overlapping requests only**, not edits made from a stale screen: `Version` is not exposed as an ETag. This meets A21 as written.
- **No automatic retries** of database operations. Startup ordering relies on healthchecks and `restart: on-failure`.
- **Migrations run at API startup**, which assumes a single instance.
- **The API's database role owns the schema**, so it could drop its own append-only triggers. Production would use a separate non-owner role without UPDATE, DELETE or TRUNCATE rights (ADR-005).
- **The `web` container runs nginx with its default root master process.** Only the API was required to be non-root, and it is.
- **Small UI and log details:** after a 422 on Issue the quote page shows the notice but doesn't reload (the spec requires a reload only on 409), and routes mapped at a group root are logged with a trailing slash.
- **Date fields show the agent's own date, not Madrid's (finding U1).** "Today" is the Madrid date (A11), so an agent in another time zone can pick, near midnight, a date the API rejects as past (422 with a clear notice). Left as is by decision: the API rule is correct and the message explains it; the improvement is listed below.
- **No authentication:** the acting agent is a free-text header, as the statement allows. Anyone can claim any agent name, so four-eyes is a workflow control, not a security control.
- **Observability stops at structured JSON logs on stdout** with W3C trace ids. There are no metrics, tracing backend or dashboards.

**With more time:**
- Authentication, with the agent taken from the identity. That would make four-eyes a real control.
- OpenTelemetry traces and metrics, with a collector in compose.
- An `Idempotency-Key` header on creates, and ETag / If-Match on policy changes.
- A non-owner database role for the API, with migrations run as a separate deployment step.
- Browser end-to-end tests (Playwright) on top of the scripted API walkthrough.
- An unprivileged nginx image.
- Make the Madrid business date visible in date fields (finding U1): agents outside that time zone can otherwise pick a date the API treats as yesterday.

**Process notes:**
- The work followed `prueba/especificacion/openspec/changes/northgate-policy-admin/tasks.md` group by group, and the commit history matches those groups.
- The frontend groups ran in parallel git worktrees and were merged back.
- The specification is kept as the active OpenSpec change (`openspec/changes/northgate-policy-admin/`), so its proposal, design and task history stay together. It is deliberately not archived; archiving it (`openspec archive northgate-policy-admin`) would merge the specs into `openspec/specs/`.
