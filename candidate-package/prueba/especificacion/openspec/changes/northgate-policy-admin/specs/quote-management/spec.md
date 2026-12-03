# Spec Delta

## Purpose

Lets an agent create a priced quote for a business, read it back, and list quotes, with the input validation and the 30-day validity that decide whether the quote can become a policy.

## ADDED Requirements

### Requirement: Create a quote
Source: R01. An agent SHALL create a quote from a business name, a business type, an insured value, and a start date. The system SHALL return the quote with its number, the annual premium from the premium-rating rules, the creation date, the last valid date, its status, and the acting agent.

#### Scenario: Quote created and priced
- **GIVEN** today is 2026-12-01 and no quote exists yet in 2026
- **WHEN** agent "ana" creates a quote for "Blue Fern Café", RetailShop, insured value 200,000.00, start date 2026-12-15
- **THEN** the response is 201 with quote number Q-2026-000001, annual premium 420.00, created on 2026-12-01, valid until 2026-12-31, status Open, created by "ana"

#### Scenario: Sequential numbering
- **GIVEN** quote Q-2026-000001 exists
- **WHEN** another quote is created in 2026
- **THEN** its number is Q-2026-000002

#### Scenario: Concurrent creations get distinct numbers
- **GIVEN** quote Q-2026-000001 exists
- **WHEN** two quotes are created at the same time in 2026
- **THEN** both are created, one with Q-2026-000002 and the other with Q-2026-000003

#### Scenario: Numbering restarts with the creation year
- **GIVEN** quotes up to Q-2026-000045 exist and today is 2027-01-01
- **WHEN** a quote is created with start date 2027-01-10
- **THEN** its number is Q-2027-000001 (the year is the Europe/Madrid creation date's year, not the start date's)

### Requirement: Start date window
Source: R01. The start date SHALL be today or up to 60 days after today. Otherwise the quote is rejected with 400 VALIDATION_FAILED and a field error on `startDate`.

#### Scenario: Start date today
- **GIVEN** today is 2026-12-01
- **WHEN** a quote is created with start date 2026-12-01
- **THEN** the quote is created

#### Scenario: Start date 60 days ahead
- **GIVEN** today is 2026-12-01
- **WHEN** a quote is created with start date 2027-01-30
- **THEN** the quote is created

#### Scenario: Start date 61 days ahead
- **GIVEN** today is 2026-12-01
- **WHEN** a quote is created with start date 2027-01-31
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `startDate`

#### Scenario: Start date in the past
- **GIVEN** today is 2026-12-01
- **WHEN** a quote is created with start date 2026-11-30
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `startDate`

### Requirement: Insured value range
Source: Rating rules. The insured value SHALL be between 10,000.00 and 2,000,000.00 inclusive, with at most 2 decimals (A04). Otherwise the quote is rejected with 400 VALIDATION_FAILED and a field error on `insuredValue`.

#### Scenario: Lower bound accepted
- **WHEN** a quote is created with insured value 10,000.00
- **THEN** the quote is created

#### Scenario: Upper bound accepted
- **WHEN** a quote is created with insured value 2,000,000.00
- **THEN** the quote is created

#### Scenario: Below the lower bound
- **WHEN** a quote is created with insured value 9,999.99
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `insuredValue`

#### Scenario: Above the upper bound
- **WHEN** a quote is created with insured value 2,000,000.01
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `insuredValue`

#### Scenario: More than 2 decimals
- **WHEN** a quote is created with insured value 50,000.005
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `insuredValue`

### Requirement: Business name and type validation
Source: R01. The business name SHALL be required, trimmed, and 2 to 200 characters long (A13). The business type SHALL be one of Office, RetailShop, Restaurant, Workshop. Violations return 400 VALIDATION_FAILED with a field error on the offending field.

#### Scenario: Name trimmed
- **WHEN** a quote is created with business name "  Blue Fern Café  "
- **THEN** the quote's business name is "Blue Fern Café"

#### Scenario: Name at the maximum length
- **WHEN** a quote is created with a business name of exactly 200 characters
- **THEN** the quote is created

#### Scenario: Name too short after trimming
- **WHEN** a quote is created with business name " A "
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `businessName`

#### Scenario: Unknown business type
- **WHEN** a quote is created with business type "Warehouse"
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `businessType`

#### Scenario: Several invalid fields reported together
- **WHEN** a quote is created with an empty business name and insured value 5,000.00
- **THEN** the response is 400 VALIDATION_FAILED with field errors on both `businessName` and `insuredValue`

### Requirement: Quote validity
Source: R01, R02. A quote created on date D SHALL be valid while today ≤ D + 30 days (A09). After that its status is Expired. Expiry is derived from the date and is never stored.

#### Scenario: Last valid day
- **GIVEN** a quote created on 2026-12-01 with status Open
- **WHEN** it is read on 2026-12-31
- **THEN** its status is Open

#### Scenario: First expired day
- **GIVEN** a quote created on 2026-12-01 with status Open
- **WHEN** it is read on 2027-01-01
- **THEN** its status is Expired

#### Scenario: Today follows the Europe/Madrid date, not UTC
- **GIVEN** a quote created on 2026-12-01 with status Open
- **WHEN** it is read when the UTC clock shows 2026-12-31T23:30:00Z (2027-01-01 00:30 in Madrid)
- **THEN** its status is Expired

### Requirement: Quote status
Source: R01, R02, R07. A quote SHALL report exactly one status, chosen in this order of precedence: Issued (a policy was issued from it), Rejected (review rejected), Expired, PendingReview (review required and not yet decided), Open (valid, review not required or approved; issue still requires the start date not to have passed, A10).

#### Scenario: Pending review quote that expires
- **GIVEN** a quote created on 2026-12-01 that requires review and has no decision
- **WHEN** it is read on 2027-01-01
- **THEN** its status is Expired

#### Scenario: Issued quote is never shown as expired
- **GIVEN** a quote created on 2026-12-01 and issued on 2026-12-10
- **WHEN** it is read on 2027-01-15
- **THEN** its status is Issued and it references the policy number

### Requirement: Read and list quotes
Source: R01, R07. An agent SHALL read a quote by its number, and list quotes newest first, optionally filtered by status, with the same pagination rules as policy search. An unknown quote number returns 404 NOT_FOUND.

#### Scenario: Read an existing quote
- **WHEN** an agent reads quote Q-2026-000001
- **THEN** the response is 200 with the quote's fields and current status

#### Scenario: Unknown quote
- **WHEN** an agent reads quote Q-2026-999999
- **THEN** the response is 404 NOT_FOUND

#### Scenario: List quotes pending review
- **GIVEN** 3 quotes exist and 1 of them has status PendingReview
- **WHEN** an agent lists quotes with status PendingReview
- **THEN** the response contains that 1 quote and totalCount 1
