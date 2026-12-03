# ADR-004: Money, rounding, and time

- **Status:** Accepted
- **Date:** 2026-12-03
- **Design reference:** design.md D4 (also D6, D12); assumptions A01, A02, A05–A07, A11

## Context

- Premiums, pro-rata amounts, and refunds are money. Their scenarios give exact expected values to the cent, so any representation or rounding error is a test failure and, in production, a wrong charge.
- The statement does not fix the rounding mode or when rounding happens. The spec decides: half away from zero, 2 decimals (A01), once, at the end of each calculation (A02).
- .NET's default `Math.Round(decimal)` is half to even (banker's rounding), not half away from zero.
- Many rules depend on "today": quote validity (A09), start date in the past (A10), effective-date checks, derived statuses (A14). Northgate operates in Spain, so "today" is the Europe/Madrid date (A11), which differs from the UTC date around midnight.
- Rules that depend on "today" must be testable at the exact dates in the scenarios.
- Term length and days remaining are calendar arithmetic with a leap-year edge case (A05–A07).

## Decision

**Money**
- `decimal` everywhere money appears: domain, API, persistence, contract (a number with at most 2 decimals). Never `double` or `float`.
- One helper, `Money.Round(decimal)`, using `MidpointRounding.AwayFromZero` to 2 decimals. It is called **only at the end of each calculation**: the annual premium after loading and minimum, and a movement after proration. Intermediate values are not rounded.
- Money is stored as PostgreSQL `numeric(12,2)` (ADR-002), an exact decimal. Values are always rounded by `Money.Round` or limited to 2 decimals by validation before they are stored, so the column never has to round them itself.
- **Money is calculated in C#, not in SQL.** Net premium is summed in memory from a policy's movements (a handful of rows), so there is one implementation of every calculation and of its rounding. Filtering or ordering by money in SQL would be exact, but no current use case needs it.

**Time**
- `TimeProvider` is injected; logic never calls `DateTime.Now`, `DateTime.UtcNow`, or `DateTimeOffset.Now`.
- One `BusinessClock` service gives "today": `TimeProvider.GetUtcNow()` converted to `Europe/Madrid` (`TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid")`), returned as `DateOnly`. Business dates (start, effective, term end) are `DateOnly`.
- Timestamps (`recordedAt`, `createdAt`, `issuedAt`) are UTC from the same `TimeProvider`, set by the server only.
- Tests use `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing) pinned to each scenario's date.
- A startup check resolves the Europe/Madrid time zone, so a missing zone fails at start, not on the first request.

**Term arithmetic** (in `PolicyTerm`, D12)
- Term end = `start.AddYears(1).AddDays(-1)`, except a 29 February start, which ends on 28 February of the next year (A07).
- Term days = `end.DayNumber − start.DayNumber + 1` (both ends included, A05).
- Days remaining from effective date E = `end.DayNumber − E.DayNumber + 1` (A06).

## Consequences

**Positive**
- Amounts are exact and reproducible; the scenarios' cent values can be asserted with equality.
- One rounding function means one place to change if the business changes the rounding rule.
- Every date rule is testable at any date without waiting or changing the machine clock.
- Madrid-date semantics are explicit: a quote created at 00:30 Madrid time on 1 January belongs to the new year (numbering, A12) even though UTC is still 31 December.

**Negative / accepted trade-offs**
- Every service that needs "today" must take `BusinessClock` (or `TimeProvider`) as a dependency.
- Calculations stay in C#; reporting that aggregates money across many policies could move to SQL later, since `numeric` is exact.
- Time zone ids differ by OS. .NET resolves IANA ids on Windows through ICU, and on Linux from the system time zone data. The API container image must include that data, so no Alpine or "chiseled" images (ADR-002). The startup check makes a failure visible immediately.
- The rule "round once at the end" must be respected by every new calculation; the spec scenarios with exact cent values are the guard. The group 12 check (task 12.1) greps for `DateTime.Now`, `DateTime.UtcNow`, and `double`/`float` money.

## Alternatives considered

1. **`double` / `float`** — binary floating point cannot represent most cent values exactly (0.1 + 0.2 ≠ 0.3). Rejected.
2. **Integer minor units (cents as `long`)** — exact and fast, and a common choice. Rejected here because the rating rates and pro-rata ratios produce fractional cents mid-calculation, which would need extra scaling; `decimal` gives the same exactness with simpler code.
3. **Banker's rounding (`MidpointRounding.ToEven`, the .NET default)** — statistically unbiased over many values, but not what A01 specifies and not what agents expect on a single amount. Rejected.
4. **Rounding at each step** (for example the rate, then the loading) — accumulates errors and gives results that differ from the spec scenarios (A02). Rejected.
5. **"Today" as the UTC date, or the server's local date** — UTC is wrong for an hour or two every night in Madrid; the server's local date depends on where it is deployed. Rejected.
6. **`DateTime.Now` with a static ambient clock for tests** — global mutable state, unsafe for parallel tests; `TimeProvider` is the .NET standard abstraction. Rejected.

## What would change this decision

- Multiple currencies → a `Money` value type carrying currency, with per-currency decimal places.
- Operations in more than one country → the business time zone becomes per policy or per branch instead of one constant.
- A regulator prescribing a different rounding rule → change `Money.Round` and the affected scenarios.
