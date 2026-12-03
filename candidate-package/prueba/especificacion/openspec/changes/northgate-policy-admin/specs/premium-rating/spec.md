# Spec Delta

## Purpose

Defines how the annual premium of a quote or policy version is calculated, how a policy term is dated, and how pro-rata premium amounts are computed, so that every agent gets the same numbers.

## ADDED Requirements

### Requirement: Base annual premium by business type
Source: Rating rules. The system SHALL calculate the base annual premium as insured value ÷ 1,000 × the rate for the business type: Office 1.20, RetailShop 2.10, Restaurant 3.40, Workshop 4.50.

#### Scenario: Retail shop base premium
- **WHEN** the premium is calculated for business type RetailShop and insured value 200,000.00
- **THEN** the annual premium is 420.00

#### Scenario: Restaurant base premium
- **WHEN** the premium is calculated for business type Restaurant and insured value 250,000.00
- **THEN** the annual premium is 850.00

#### Scenario: Workshop base premium
- **WHEN** the premium is calculated for business type Workshop and insured value 300,000.00
- **THEN** the annual premium is 1,350.00

#### Scenario: Office base premium
- **WHEN** the premium is calculated for business type Office and insured value 400,000.00
- **THEN** the annual premium is 480.00

### Requirement: Large-value loading
Source: Rating rules. The system SHALL add a 10% loading to the base premium when the insured value is strictly greater than 500,000.00 (A03).

#### Scenario: Exactly 500,000 has no loading
- **WHEN** the premium is calculated for Restaurant and insured value 500,000.00
- **THEN** the annual premium is 1,700.00

#### Scenario: One cent above 500,000 has the loading
- **WHEN** the premium is calculated for Restaurant and insured value 500,000.01
- **THEN** the annual premium is 1,870.00

#### Scenario: Maximum insured value with loading
- **WHEN** the premium is calculated for Workshop and insured value 2,000,000.00
- **THEN** the annual premium is 9,900.00

### Requirement: Minimum annual premium
Source: Rating rules. The system SHALL never return an annual premium lower than 150.00. The minimum is applied after the loading (A03).

#### Scenario: Small insured value is raised to the minimum
- **WHEN** the premium is calculated for Office and insured value 10,000.00
- **THEN** the annual premium is 150.00

#### Scenario: Premium exactly at the minimum
- **WHEN** the premium is calculated for Office and insured value 125,000.00
- **THEN** the annual premium is 150.00

#### Scenario: Premium just above the minimum
- **WHEN** the premium is calculated for Office and insured value 125,010.00
- **THEN** the annual premium is 150.01

### Requirement: Rounding of amounts
Source: Rating rules (two decimals). The system SHALL round every calculated amount to 2 decimals, half away from zero, once at the end of the calculation and not at intermediate steps (A01, A02).

#### Scenario: Midpoint rounds away from zero
- **WHEN** the premium is calculated for RetailShop and insured value 100,050.00 (unrounded 210.105)
- **THEN** the annual premium is 210.11

#### Scenario: No intermediate rounding before the loading
- **WHEN** the premium is calculated for Workshop and insured value 500,010.00 (base 2,250.045, with loading 2,475.0495)
- **THEN** the annual premium is 2,475.05 (rounding the base first would wrongly give 2,475.06)

#### Scenario: Negative midpoint rounds away from zero
- **WHEN** a pro-rata amount evaluates to −0.125 before rounding
- **THEN** the amount is −0.13

### Requirement: Policy term dates
Source: Term definition. A term SHALL start on the start date and end on the day before the same calendar date one year later. For a 29 February start, the same calendar date is taken as 1 March (A07). Term days count both start and end dates (A05).

#### Scenario: Regular term
- **WHEN** the term is calculated for start date 2026-12-15
- **THEN** the term ends on 2027-12-14 and has 365 days

#### Scenario: Term containing 29 February
- **WHEN** the term is calculated for start date 2027-03-01
- **THEN** the term ends on 2028-02-29 and has 366 days

#### Scenario: Term starting on 29 February
- **WHEN** the term is calculated for start date 2028-02-29
- **THEN** the term ends on 2029-02-28 and has 366 days

### Requirement: Days remaining in the term
Source: R03, R04. The days remaining for an effective date SHALL be counted from the effective date to the term end, both included (A06).

#### Scenario: Mid-term effective date
- **WHEN** the days remaining are calculated for term 2026-12-15 to 2027-12-14 and effective date 2027-06-15
- **THEN** the days remaining are 183 of 365

#### Scenario: Effective on the start date
- **WHEN** the days remaining are calculated for term 2026-12-15 to 2027-12-14 and effective date 2026-12-15
- **THEN** the days remaining are 365 of 365

#### Scenario: Effective on the end date
- **WHEN** the days remaining are calculated for term 2026-12-15 to 2027-12-14 and effective date 2027-12-14
- **THEN** the days remaining are 1 of 365

### Requirement: Pro-rata amount
Source: R03, R04. A pro-rata amount SHALL equal the annual amount × days remaining ÷ term days, rounded once at the end (A02, A08). A positive amount is charged; a negative amount is returned.

#### Scenario: Additional premium
- **WHEN** the pro-rata amount is calculated for an annual difference of +210.00 with 183 of 365 days remaining
- **THEN** the amount is +105.29

#### Scenario: Return premium
- **WHEN** the pro-rata amount is calculated for an annual difference of −210.00 with 183 of 365 days remaining
- **THEN** the amount is −105.29

#### Scenario: Full term
- **WHEN** the pro-rata amount is calculated for an annual difference of +210.00 with 365 of 365 days remaining
- **THEN** the amount is +210.00

#### Scenario: Leap-year term uses 366 days
- **WHEN** the pro-rata amount is calculated for an annual amount of −420.00 with 182 of 366 days remaining
- **THEN** the amount is −208.85
