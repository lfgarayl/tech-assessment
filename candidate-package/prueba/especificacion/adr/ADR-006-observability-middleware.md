# ADR-006: Request logging and error observability through middleware

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D13 (also D3); spec `api-errors` "Requests and errors are logged"; assumption A25

## Context

- Every error response carries a `traceId`, and the frontend shows it on server errors so an agent can quote it (ADR-003). That reference is only useful if the server writes log entries with the same id.
- Business traceability (who, when, why) lives in the database (NFR1, ADR-005). Logs answer a different question — what happened to a request, how long it took, why it failed — including **rejected attempts**, which the database does not record.
- Logging written by hand in each endpoint drifts; cross-cutting behavior belongs in the middleware pipeline.
- Container logs are read from stdout; collectors expect one structured entry per line.
- Since .NET 10, the framework does not log an exception that an `IExceptionHandler` reports as handled.

## Decision

- **Request logging is a custom middleware**, outermost in the pipeline. It writes **one structured entry per request** — route, status, duration, agent, error code — when the response is complete, whatever happened inside.
- **Error logging happens in the global exception handler** (ADR-003): unexpected errors at Error with the exception, rejections at Information with their code.
- **One trace id joins everything**: the response `traceId` is the W3C trace id the logging framework already attaches to every entry of the request.
- **Health endpoints** (liveness and readiness) let the container platform know when the API can serve requests.
- **Never logged:** bodies, query strings, headers other than the agent name, SQL parameter values.
- **Output:** the built-in .NET JSON console formatter, one entry per line on stdout. No logging library.

Pipeline order, entry fields, log levels, and health checks are in design.md D13.

## Consequences

**Positive**
- An agent's reference leads straight to the server entries for that request, exception included.
- Every request is logged the same way with no code in endpoints; new endpoints are covered automatically.
- Rejected attempts (self-approval, expired quotes, conflicts) are visible with agent and code.
- W3C trace ids make a later move to OpenTelemetry a configuration step.

**Negative / accepted trade-offs**
- JSON lines are harder to read in a terminal than plain text; accepted for one format everywhere.
- Logs are not an audit trail: they can be lost or rotated. Only the database records are authoritative.
- One entry per request, reads included, adds volume; acceptable at back-office load.
- The agent name is self-declared (A18), so it is as trustworthy in logs as in the database.

## Alternatives considered

1. **Logging inside each endpoint** — explicit, but duplicated, inconsistent, and easy to forget. Rejected.
2. **Built-in `HttpLogging` middleware** — allow-list based, with duration and combined entries, but no route pattern or error code without a custom interceptor. A small custom middleware states exactly what is logged. Rejected.
3. **Serilog** — rich sinks and enrichers, but extra dependencies for what the built-in JSON formatter already does; code uses `ILogger<T>`, so switching later is a host change. Rejected for the time box.
4. **OpenTelemetry** (traces, metrics, a collector in compose) — the production answer. Rejected for the time box; the next step.
5. **Recording rejected attempts in a database table** — durable, but not required by NFR1 and mixes diagnostics into business data. Rejected.

## What would change this decision

- Production hosting → OpenTelemetry for traces and metrics, logs shipped to central storage with retention.
- A regulatory need to keep rejected attempts → record them as business data.
