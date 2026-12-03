# ADR-005: Append-only premium ledger

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D5 (also D6); spec `premium-ledger`; assumptions A18, A19

## Context

- NFR1: every change to a policy's premium must be traceable — who, when, why — and the history trustworthy. The spec requires that the API offers no update or delete of a movement **and** that the database rejects one.
- Corrections are made by recording new movements, as in accounting: a lower insured value records a negative (return) movement; a cancellation records a negative refund (A08).
- Net premium charged is the sum of all movements (A19), so a single altered row would silently change what the customer was charged.
- A change and its movement must be stored together or not at all.

## Decision

Premium movements live in **one append-only table**, protected in three layers:

1. **API** — no endpoint updates or deletes a movement.
2. **Code** — a movement is created through its constructor and has no setters afterwards; no repository method updates or deletes movements. Who and when are set by the server, never taken from the request body.
3. **Database** — triggers reject every `UPDATE`, `DELETE`, and `TRUNCATE` on the table, for every role.

Every write that produces a movement — issue, endorsement, cancellation — runs in **one database transaction** with the rest of the change.

The trigger SQL and the transaction pattern are in design.md D5.

## Consequences

**Positive**
- The guarantee holds even against code that bypasses the domain, including raw SQL; tests run direct `UPDATE`, `DELETE`, and `TRUNCATE` statements against it.
- Net premium and history can always be rebuilt from the movements alone.

**Negative / accepted trade-offs**
- A wrongly recorded movement cannot be fixed in place; it needs a compensating movement. Intended, but mistakes stay visible forever.
- Cascading deletes and truncates are blocked too. There is no delete path for policies by design, and tests cannot clean up by deleting rows; each test gets a fresh database instead.
- The demo seed may write backdated policies directly but must still only *insert* movements.
- Triggers do not stop the table owner, who can disable or drop them. In production the API should connect with a role that does not own the table and has no `UPDATE`, `DELETE`, or `TRUNCATE` privilege on it. Out of scope here, because the API applies its own migrations.

## Alternatives considered

1. **Event sourcing of the policy** — fits NFR1 naturally, but needs projections, rebuild logic, and versioned event schemas. Rejected for the time box; a future option if more of the policy must be audited the same way.
2. **Enforcement in application code only** — simple, but the spec requires the database to reject changes, and code-only rules do not survive a new code path or a manual fix. Rejected.
3. **Database permissions only** (no triggers) — the standard production control, but it needs separate roles for migrations and the API. Kept as a production recommendation (see Consequences).
4. **Mutable movements with an audit table** — the current row can still change, and the audit table needs its own protection. Rejected.
5. **Soft delete or a reversal flag on the original row** — needs an `UPDATE`, which breaks append-only; a compensating movement does the same job. Rejected.

## What would change this decision

- A regulatory need for tamper *evidence*, not just prevention → hash-chain each movement to the previous one, or use a ledger database.
- Audit beyond premium, on every policy attribute → reconsider event sourcing.
