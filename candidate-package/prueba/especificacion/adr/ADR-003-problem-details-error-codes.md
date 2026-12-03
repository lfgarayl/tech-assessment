# ADR-003: RFC 9457 Problem Details with stable error codes

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D3; spec `api-errors`; assumption A24

## Context

- NFR2 requires every validation and business-rule failure to have one consistent, machine-readable shape, and the frontend must turn it into a message the agent understands, next to the field for field errors.
- Frontend and backend are built in parallel against a frozen contract, so error identifiers must be part of that contract, not free text. Messages change; identifiers must not.
- ASP.NET Core produces some errors itself (binding failures, unknown routes, wrong methods), by default with empty or framework-specific bodies. They must not escape the format.
- Unexpected failures must not leak internals.

## Decision

- **One format for every error:** RFC 9457 Problem Details (`application/problem+json`) extended with a stable upper-snake-case `code` and a `traceId`; validation errors add `errors`, a map from JSON field (or header) name to `{ code, message }` entries.
- **Status by kind of error** (A24): 400 invalid input, 404 unknown resource, 405 wrong method, 409 concurrency conflict, 422 business rule, 500 unexpected. The code catalogue is closed and lives in the spec and the contract; adding a code is a spec change.
- **One writer, one exception handler.** A single Problem Details writer produces every error response. Field validation uses FluentValidation with a declared code per rule. Domain rule violations throw one `BusinessRuleException(code, detail)`, mapped centrally by a global `IExceptionHandler`. Framework-generated errors are routed through the same writer. Binding is arranged so that bad values become field errors rather than whole-request failures.
- **500s say nothing internal**: a generic `detail` and the `traceId`, which leads to the server log (ADR-006).
- The frontend parses one `ApiError` shape, copies field errors onto form controls, and maps `code` to a message, falling back to `detail`.

The mapping rules, binding arrangements, and order of checks are in design.md D3.

## Consequences

**Positive**
- One shape described once in the contract; one parser and one message table in the frontend.
- Codes are a stable API surface: wording can change without breaking clients.
- Status mapping lives in one place, so endpoints stay short and cannot drift.

**Negative / accepted trade-offs**
- Business rules use exceptions for control flow. Mitigated: one exception type, thrown only by the domain, mapped only in the handler.
- Some framework defaults must be overridden (binding enums and query numbers as strings, throwing on bad requests in every environment); tests cover each one.
- The catalogue is kept in step in three places: spec, contract, and the frontend message map. The catalogue requirement and frontend tests are the guard.

## Alternatives considered

1. **Result type instead of exceptions** — explicit control flow, but more code in every endpoint for the same observable behavior. Rejected for the time box; revisit if the domain grows.
2. **ASP.NET Core default `ValidationProblemDetails` only** — free, but field errors are message strings with no code, and business rules have no `code` at all, so the frontend would match on text. Rejected.
3. **A custom error envelope** (`{ success, errorCode, message }`) — simple, but non-standard; RFC 9457 is native to ASP.NET Core and understood by tooling. Rejected.
4. **400 for every client error, including business rules** — the frontend could not tell "fix the form" from "not allowed now". Rejected in favor of 422 (A24).

## What would change this decision

- More clients than the Angular SPA → publish the code catalogue as a versioned document with resolvable `type` URIs per code.
- Localization → keep codes; move messages entirely to the clients.
