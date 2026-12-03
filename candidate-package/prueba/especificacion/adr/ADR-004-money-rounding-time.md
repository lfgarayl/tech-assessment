# ADR-004: Money, rounding, and time

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D4 (also D12); assumptions A01, A02, A05–A07, A11

## Context

- Premiums, pro-rata amounts, and refunds are money. The scenarios give exact expected values to the cent, so any representation or rounding error is a test failure, and in production a wrong charge.
- The statement does not fix the rounding mode or when rounding happens; the spec decides it (A01, A02). .NET's default `Math.Round` is half to even, which is not what the spec says.
- Many rules depend on "today" (quote validity, backdating, effective dates, derived statuses). Northgate operates in Spain, so "today" is the Europe/Madrid date (A11), which differs from the UTC date around midnight.
- Date-dependent rules must be testable at the exact dates in the scenarios.

## Decision

**Money**
- `decimal` everywhere money appears: domain, API, persistence, contract. Never `double` or `float`.
- Round **half away from zero, to 2 decimals**, through **one** helper, **once, at the end** of each calculation: the annual premium after loading and minimum, a movement after proration.
- Money is calculated in C# only, never in SQL, so there is one implementation of each calculation and of its rounding.

**Time**
- "Now" comes only from an injected `TimeProvider`; logic never reads the system clock.
- "Today" is the Europe/Madrid calendar date, given by one `BusinessClock` service. Business dates are `DateOnly`; recording timestamps are UTC and set by the server only.
- Term length and days remaining count both ends (A05, A06); a 29 February start ends on 28 February (A07).

Formulas, the time zone lookup, column types, and the startup check are in design.md D4.

## Consequences

**Positive**
- Amounts are exact and reproducible; tests assert cent values with equality.
- One rounding function: one place to change if the business changes the rule.
- Every date rule is testable at any date with `FakeTimeProvider`.
- Madrid semantics are explicit: a quote created at 00:30 Madrid time on 1 January belongs to the new year (A12), even though UTC is still 31 December.

**Negative / accepted trade-offs**
- Every service that needs "today" takes `BusinessClock` or `TimeProvider` as a dependency.
- "Round once at the end" must be respected by every new calculation; the exact-value scenarios are the guard.
- Time zone data must exist on the host and in the container image; a startup check fails fast if it does not.

## Alternatives considered

1. **`double` / `float`** — binary floating point cannot represent most cent values exactly. Rejected.
2. **Integer minor units (cents as `long`)** — exact and fast, but rates and pro-rata ratios produce fractional cents mid-calculation and would need extra scaling; `decimal` is equally exact with simpler code. Rejected.
3. **Banker's rounding** (the .NET default) — unbiased over many values, but not A01 and not what agents expect on a single amount. Rejected.
4. **Rounding at each step** — accumulates errors and gives results that differ from the scenarios (A02). Rejected.
5. **"Today" as the UTC date, or the server's local date** — UTC is wrong for an hour or two every night in Madrid; the server's local date depends on where it runs. Rejected.
6. **`DateTime.Now` with a static test clock** — global mutable state, unsafe for parallel tests. Rejected.

## What would change this decision

- Multiple currencies → a `Money` value type that carries its currency and decimal places.
- Operations in more than one country → the business time zone per policy or branch instead of one constant.
- A regulator prescribing a different rounding rule → change the one helper and the affected scenarios.
