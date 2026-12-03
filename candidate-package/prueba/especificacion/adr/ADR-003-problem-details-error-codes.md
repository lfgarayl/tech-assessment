# ADR-003: RFC 9457 Problem Details with stable error codes

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D3; spec `api-errors`; assumption A24

## Context

- NFR2 requires every validation and business-rule failure to have one consistent, machine-readable shape, and the frontend must turn it into a message the agent understands, next to the field when it is a field error.
- The frontend and backend are built in parallel against a frozen contract, so error identifiers must be part of that contract, not free text.
- Messages change; identifiers must not. The frontend maps by identifier and falls back to the server's `detail` for codes it does not know.
- Two binding pitfalls in ASP.NET Core would otherwise lose field errors:
  - An unknown enum value (for example business type "Warehouse") fails deserialization of the whole body, so the field never reaches validation.
  - An unparseable date fails in the JSON deserializer, not in validation.
- Unexpected failures must not leak internals (stack traces, exception messages).

## Decision

**One error format.** Every error is `application/problem+json` (RFC 9457) with `type`, `title`, `status`, `detail`, `code`, and `traceId`, all always present. `code` is stable upper snake case. Validation errors add `errors`: a map from the JSON field name (or the header name, `X-Agent-Name`) to a list of `{ code, message }`.

**Status codes by kind (A24):**

| Status | Codes |
|---|---|
| 400 | VALIDATION_FAILED, AGENT_REQUIRED |
| 404 | NOT_FOUND |
| 409 | CONFLICT |
| 422 | Business rules: QUOTE_EXPIRED, QUOTE_ALREADY_ISSUED, QUOTE_REVIEW_REQUIRED, QUOTE_START_DATE_PASSED, QUOTE_NOT_PENDING_REVIEW, SELF_APPROVAL_NOT_ALLOWED, POLICY_NOT_ACTIVE, EFFECTIVE_DATE_OUT_OF_RANGE, EFFECTIVE_DATE_OUT_OF_SEQUENCE, NO_CHANGE |
| 500 | INTERNAL_ERROR |

Field error codes: REQUIRED, OUT_OF_RANGE, TOO_SHORT, TOO_LONG, INVALID_VALUE, INVALID_FORMAT. The catalogue is closed: adding a code is a spec and contract change.

**How the backend produces them:**
- **Validation** with FluentValidation. Each rule declares its field error code; failures become 400 VALIDATION_FAILED with `errors` keyed by JSON field name.
- **Binding does not swallow field errors.** `businessType` and `status` are bound as strings and checked by the validator (INVALID_VALUE). A `JsonException` that carries a property path (for example `$.startDate`) becomes INVALID_FORMAT on that field. A body that is not JSON at all becomes VALIDATION_FAILED without `errors`.
- **Path numbers** that do not match the number pattern are treated as unknown: 404 NOT_FOUND.
- **Business rules** throw a single `BusinessRuleException(code, detail)` from the domain. **One global `IExceptionHandler`** maps it to 422, `NotFoundException` to 404, `DbUpdateConcurrencyException` and unique-index violations (PostgreSQL error code `23505`, ADR-002) to 409, and anything else to 500 INTERNAL_ERROR with a generic `detail`.
- **`traceId`** comes from the current `Activity`.
- **`X-Agent-Name`** is checked by an endpoint filter on write endpoints (400 AGENT_REQUIRED; too long → VALIDATION_FAILED with `errors["X-Agent-Name"]` TOO_LONG).

**How the frontend uses them:** parse into an `ApiError`, copy field errors onto the matching form controls, show business errors in a notice with a message mapped from `code` (fallback to `detail`), and show a generic retry message with `traceId` for 500 and network failures.

## Consequences

**Positive**
- One shape for every error, described once in the contract; the frontend has one parser and one mapping table.
- Codes are a stable API surface ("Codes are stable" scenario): wording can change without breaking clients.
- Exception-to-status mapping lives in one place, so endpoints stay short and cannot drift.
- 500s are safe by construction; `traceId` links the user's report to the server log.

**Negative / accepted trade-offs**
- Business rules use **exceptions for control flow**. Mitigation: only one exception type for rules, thrown only from the domain and mapped only in the handler.
- Binding enums as strings means each endpoint converts and validates them explicitly.
- `JsonException` path parsing depends on System.Text.Json's error format; covered by the "Unparseable date" and "Malformed JSON" tests.
- The code catalogue must be kept in step in three places: spec, contract, and frontend message map. The "Error code catalogue" requirement and the frontend tests are the guard.

## Alternatives considered

1. **Result type instead of exceptions** (`Result<T, Error>` returned from domain operations) — explicit, no hidden control flow. Rejected for the time box: more code in every endpoint to unwrap and map, for the same observable behavior. Revisit if the domain grows.
2. **ASP.NET Core default `ValidationProblemDetails` only** — free, but its `errors` holds only message strings, with no per-field code, and business rules would have no `code` at all. The frontend would have to match on text. Rejected.
3. **A custom error envelope** (`{ success, errorCode, message }`) — easy to read, but non-standard; RFC 9457 is supported natively by ASP.NET Core and understood by tooling. Rejected.
4. **400 for every client error, including business rules** — simpler, but the frontend could not tell "fix the form" from "this action is not allowed now". 422 for business rules (A24) keeps them distinct. Rejected.

## What would change this decision

- Many clients beyond the Angular SPA → publish the code catalogue as a versioned document and make `type` resolvable URIs per code.
- Localization → keep codes, move messages entirely to the clients.
