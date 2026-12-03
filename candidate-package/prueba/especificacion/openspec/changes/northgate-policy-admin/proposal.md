# Proposal

## Why

Northgate Cover's agents price policies and handle changes in spreadsheets, and the numbers often disagree between agents. One web application that applies a single set of rating and pro-rata rules, and keeps a traceable, unalterable record of every premium movement, removes those disagreements.

## What Changes

New system (greenfield): an Angular single-page application for agents, backed by a .NET Web API with its own database.

- Agents create **quotes** priced by the rating rules (R01).
- Some quotes need a **review** by a second agent before issue (R07, rule designed in this change).
- Agents **issue** a policy from a valid quote (R02), **endorse** its insured value (R03), and **cancel** it (R04), with pro-rata premium movements.
- Agents open a policy's **history**: versions, premium movements, premium in force (R05).
- Agents **search** policies by number or business name, filter by status, with pagination (R06).
- Every premium movement records who, when, and why, and cannot be altered (NFR1).
- Every validation and business-rule failure is returned in one machine-readable error format and shown meaningfully in the UI (NFR2).

### In scope

R01, R02, R03, R04, R05, R06, R07, NFR1, NFR2, as specified in `specs/`.

### Out of scope

- Authentication and authorization. A single agent role; the acting agent is identified by the `X-Agent-Name` request header (A18).
- Payments, invoicing, documents, emails, and notifications.
- Renewals, reinstatement of cancelled policies, and endorsements of anything other than insured value.
- Editing or deleting quotes; re-evaluating the review rule on endorsements.
- Multi-currency, localization (UI in English, amounts in euros).
- Production concerns: deployment, monitoring backends (metrics, tracing, dashboards, log storage), high availability (see ADR-001 for the scaling path). Structured request and error logs are in scope (A25).

## Assumptions

Each assumption resolves an ambiguity in `ENUNCIADO.md`. They were agreed before writing the specs.

**Calculation**
- **A01** Rounding: half away from zero, to 2 decimals.
- **A02** Rounding happens once, at the end of each calculation: the annual premium after loading and minimum; a movement after proration.
- **A03** "Above 500,000" means strictly greater: 500,000.00 has no loading, 500,000.01 has it. The 150.00 minimum is applied after the loading.
- **A04** Insured value: 10,000.00 to 2,000,000.00 inclusive, at most 2 decimals.

**Term and proration**
- **A05** Term days: actual days of the term, counting start and end dates (365, or 366 if the term contains 29 February).
- **A06** Days remaining from effective date E: from E to term end, both included. E = start date gives the full term; E = end date gives 1 day.
- **A07** Start date 29 February: the "same calendar date one year later" is taken as 1 March, so the term ends on 28 February.
- **A08** Pro-rata amount = (new annual premium − current annual premium) × days remaining ÷ term days. A negative amount is a return premium. A cancellation refund = current annual premium × days remaining ÷ term days, recorded as a negative amount.

**Quotes and issue**
- **A09** A quote created on date D can be issued while today ≤ D + 30 days. On D + 31 it is expired.
- **A10** A quote whose start date is already in the past cannot be issued; the agent creates a new quote. No backdated cover.
- **A11** "Today" is the current date in the Europe/Madrid time zone.
- **A12** Quote numbers `Q-YYYY-NNNNNN` and policy numbers `NGC-YYYY-NNNNNN`, sequential per year. The year is that of the Europe/Madrid date when the quote is created or the policy is issued, not the start date.
- **A13** Business name is required, trimmed, 2 to 200 characters.

**Policy lifecycle**
- **A14** Policy status: **Active** (issued, not cancelled, today ≤ term end — includes policies whose term has not started yet), **Cancelled**, **Expired** (today > term end and not cancelled). Expired is derived from the date, never stored.
- **A15** Several endorsements per term are allowed. Each creates a new policy version and prorates from the premium in force. The effective date of an endorsement or cancellation cannot be earlier than the effective date of the latest version (no out-of-sequence changes).
- **A16** An endorsement with the same insured value is rejected. If the insured value changes but the annual premium does not (both at the minimum), the endorsement is accepted and a 0.00 movement is recorded.
- **A17** A cancellation takes effect in the record immediately: the policy becomes Cancelled when the cancellation is recorded, even if its effective date is in the future.

**Traceability, history, search**
- **A18** Who: the `X-Agent-Name` header, required on every write request. When: the recording timestamp (UTC) and the effective date. Why: a reason typed by the agent for endorsements, cancellations, and review decisions; generated automatically for issue.
- **A19** "Premium currently in force" is the annual premium of the latest policy version. The history also shows the net premium charged, the sum of all movements.
- **A20** Search: one text query matching a policy number by prefix or a business name by substring, case-insensitive; optional status filter; page size 20 by default, 100 maximum; newest policies first.
- **A21** A quote becomes at most one policy even under concurrent requests; concurrent changes to the same policy are detected and the later one is rejected.

**Quote review (R07)**
- **A22** A quote requires review when its insured value is above 1,000,000.00, or when its business type is Restaurant or Workshop and its insured value is above 750,000.00. Rationale: high exposure, and trades with higher fire risk (kitchens, machinery). Thresholds and types are configuration; a quote keeps the reasons evaluated when it was created.
- **A23** Approving or rejecting needs a reason and must be done by a different agent from the one who created the quote (four-eyes); agent names are compared ignoring case and surrounding spaces, so "Ana" counts as "ana". When a decision breaks both the status rule and four-eyes, the status error wins, so the error agrees with the status the agent sees. Approval does not extend the 30-day validity.

**Errors**
- **A24** Errors use RFC 9457 Problem Details with a stable `code`: 400 for malformed or invalid input, 404 for unknown resources, 409 for concurrency conflicts, 422 for business-rule violations.
- **A25** The `traceId` shown to the agent must lead to the server log entries for that request. The API writes structured logs: one entry per request (method, route, status, duration, agent, error code) and one entry per unexpected error with the exception, all carrying the `traceId`. Request bodies are never logged. Rejected attempts appear in logs, not in the database. (Added during the group 1 review.)

## Capabilities

### New Capabilities
- `premium-rating`: Annual premium calculation, policy term dates, and pro-rata amounts.
- `quote-management`: Creating, reading, and listing quotes, input validation, and quote validity.
- `quote-review`: The rule that flags quotes for review, and approving or rejecting them.
- `policy-issuance`: Issuing a policy from a valid quote.
- `policy-endorsement`: Changing the insured value of an active policy with a pro-rata premium movement.
- `policy-cancellation`: Cancelling an active policy with a pro-rata refund.
- `policy-history`: A policy's status, versions, premium movements, and premium in force.
- `policy-search`: Searching, filtering, and paginating policies.
- `premium-ledger`: Traceability and immutability of premium movements.
- `api-errors`: The error format of the API and how the frontend presents errors.

### Modified Capabilities

None (greenfield).

## Impact

- New code: `prueba/src/backend/` (.NET 10 Web API, EF Core + PostgreSQL), `prueba/src/frontend/` (Angular 21), tests in `prueba/tests/`, and `prueba/compose.yaml` to run database, API, and frontend with Docker (ADR-002).
- Running the solution and its integration tests requires Docker.
- New contract: `prueba/especificacion/contract/openapi.yaml`, the frontend–backend contract.
- New architecture records: `prueba/especificacion/adr/`.
