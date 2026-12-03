# ADR-005: Append-only premium ledger

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D5 (also D6); spec `premium-ledger`; assumptions A18, A19

## Context

- NFR1: every change to a policy's premium must be traceable — who, when, why — and the history must be trustworthy. The spec requires that the API offers no update or delete of a movement **and** that the database rejects one (`premium-ledger` "Movements are append-only").
- Corrections are made by recording new movements, as in accounting: an endorsement that lowers the insured value records a negative (return premium) movement; a cancellation records a negative refund (A08).
- Net premium charged is the sum of all movements (A19), so a single altered row would silently change what the customer was charged.
- A change and its movement must be stored together or not at all (`premium-ledger` "Atomic recording").
- Application-level discipline alone does not protect against a future code path, a migration script, or a manual SQL fix.

## Decision

Premium movements live in one **append-only table**, `PremiumMovements` (Id, PolicyId, VersionNumber, Type, EffectiveDate, Amount, RecordedAt, RecordedBy, Reason), protected in three layers:

1. **API** — no endpoint updates or deletes a movement. PUT, PATCH, or DELETE on a policy's movements returns 404 or 405.
2. **Domain / code** — the movement entity is created through its constructor and exposes no setters afterwards. No repository method updates or deletes movements. `RecordedAt` and `RecordedBy` are set by the server (from `TimeProvider` and `X-Agent-Name`), never from the request body.
3. **Database** — PostgreSQL triggers, created in a migration (ADR-002), reject any change to stored rows, including `TRUNCATE`, which does not fire row-level DELETE triggers:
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
   The migration's `Down` drops both triggers and the function.

**Atomicity:** every write that produces a movement — issue (policy, version 1, Issue movement, quote marked issued), endorsement (version, movement, policy `Version` increment), cancellation (cancellation fields, movement, policy `Version` increment) — runs in one EF Core transaction: `SaveChanges` is called once per request.

## Consequences

**Positive**
- The guarantee holds even against code that bypasses the domain, including raw SQL; it is verified by direct UPDATE, DELETE, and TRUNCATE tests (group 6).
- Net premium and history are always reconstructible from the movements alone.
- Correction by compensation is explicit and visible in the history, with its own agent, time, and reason.

**Negative / accepted trade-offs**
- A wrongly recorded movement cannot be fixed in place; it needs a compensating movement. Intended, but it means mistakes stay visible forever.
- **Cascade deletes and truncates are blocked too.** Deleting a policy that has movements, or `TRUNCATE ... CASCADE` on a parent table, fails. There is no delete path for policies by design. **Tests cannot clean up by deleting rows**: each test gets a fresh database copied from a template instead (design.md D11).
- **The Development seed** writes backdated policies directly to the database (task 8.3) but must still *insert* movements, never update them.
- Triggers are PL/pgSQL: a change of engine must rewrite them (ADR-002). Inserts are unaffected, because the triggers fire only on UPDATE, DELETE, and TRUNCATE.
- The triggers protect against accidents and software bugs, not against a database owner, who can drop them. A production setup would also run the API with a database role that has no UPDATE, DELETE, or TRUNCATE privilege on `PremiumMovements` and does not own the table. Out of scope here: the API owns the schema because it applies migrations at startup. Tamper evidence would need more (see below).

## Alternatives considered

1. **Event sourcing of the policy** — the policy's events are the source of truth and state is a projection. Fits NFR1 naturally, but needs projections, rebuild logic, and versioned event schemas. Rejected for the time box; it remains a future option if more of the policy must be audited the same way.
2. **Enforcement in application code only** (no setters, no endpoints) — simple, but the spec requires the database to reject changes, and code-only rules do not survive a future code path or a manual fix. Rejected.
3. **Database permissions only** (a role without UPDATE/DELETE on the table, no triggers) — the standard production control, but it needs separate roles for migrations and for the running API, and the spec's direct-SQL scenarios would depend on which role the test connects with. Triggers fire for every role; only the table owner or a superuser can disable or drop them. Kept as a production recommendation (see Consequences), not the mechanism here.
4. **Mutable movements with an audit/history table** (update in place, copy old values elsewhere) — the "current" row can still be changed, and the audit table needs its own protection. More moving parts for a weaker guarantee. Rejected.
5. **Soft delete / reversal flag on the original row** — needs an UPDATE, which breaks append-only. A compensating movement achieves the same result. Rejected.

## What would change this decision

- A regulatory requirement for tamper evidence (not just prevention) → hash-chain each movement to the previous one, or use a ledger database.
- Audit needs extending beyond premium to every policy attribute → reconsider event sourcing.
