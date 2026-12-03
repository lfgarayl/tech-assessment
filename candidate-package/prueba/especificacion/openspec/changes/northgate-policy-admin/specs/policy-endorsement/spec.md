# Spec Delta

## Purpose

Lets an agent change the insured value of an active policy from an effective date, re-rating it and charging or returning the premium for the rest of the term.

Unless stated otherwise, scenarios use policy NGC-2026-000001: RetailShop, insured value 200,000.00, term 2026-12-15 to 2027-12-14 (365 days), annual premium 420.00, version 1, status Active.

## ADDED Requirements

### Requirement: Endorse the insured value
Source: R03. An agent SHALL change the insured value of an Active policy with an effective date and a reason of 3 to 500 characters. The system SHALL create a new policy version with the new insured value and the annual premium from the premium-rating rules, and record an Endorsement movement equal to the pro-rata of (new − current annual premium) for the days remaining.

#### Scenario: Increase
- **GIVEN** today is 2027-06-01
- **WHEN** agent "ana" endorses the insured value to 300,000.00 effective 2027-06-15 with reason "New stock"
- **THEN** the response is 200; version 2 is effective 2027-06-15 with insured value 300,000.00 and annual premium 630.00
- **AND** an Endorsement movement is recorded: effective 2027-06-15, amount +105.29, by "ana", reason "New stock"

#### Scenario: Decrease gives a return premium
- **GIVEN** today is 2027-06-01
- **WHEN** the insured value is endorsed to 100,000.00 effective 2027-06-15
- **THEN** version 2 has annual premium 210.00 and the Endorsement movement amount is −105.29

#### Scenario: Increase crossing the large-value threshold
- **GIVEN** today is 2027-06-01
- **WHEN** the insured value is endorsed to 600,000.00 effective 2027-06-15
- **THEN** version 2 has annual premium 1,386.00 and the Endorsement movement amount is +484.32

#### Scenario: Effective on the last day of the term
- **GIVEN** today is 2027-06-01
- **WHEN** the insured value is endorsed to 300,000.00 effective 2027-12-14
- **THEN** the Endorsement movement amount is +0.58

#### Scenario: Effective on the start date of a policy not yet started
- **GIVEN** today is 2026-12-10
- **WHEN** the insured value is endorsed to 300,000.00 effective 2026-12-15
- **THEN** the Endorsement movement amount is +210.00

### Requirement: Successive endorsements
Source: R03. Each endorsement SHALL prorate from the annual premium in force, which is the premium of the latest version (A15).

#### Scenario: Second endorsement
- **GIVEN** today is 2027-06-01 and the policy was endorsed to 300,000.00 effective 2027-06-15 (version 2, annual premium 630.00)
- **WHEN** the insured value is endorsed to 400,000.00 effective 2027-09-14
- **THEN** version 3 has annual premium 840.00 and the Endorsement movement amount is +52.93 (92 of 365 days)

### Requirement: Effective date within the term and not in the past
Source: R03. The effective date SHALL be today or later and between the term start and the term end inclusive. Otherwise the response is 422 EFFECTIVE_DATE_OUT_OF_RANGE.

#### Scenario: Effective yesterday
- **GIVEN** today is 2027-06-01
- **WHEN** the insured value is endorsed effective 2027-05-31
- **THEN** the response is 422 EFFECTIVE_DATE_OUT_OF_RANGE

#### Scenario: Effective after the term end
- **GIVEN** today is 2027-06-01
- **WHEN** the insured value is endorsed effective 2027-12-15
- **THEN** the response is 422 EFFECTIVE_DATE_OUT_OF_RANGE

#### Scenario: Effective before the term start
- **GIVEN** today is 2026-12-10
- **WHEN** the insured value is endorsed effective 2026-12-12
- **THEN** the response is 422 EFFECTIVE_DATE_OUT_OF_RANGE

### Requirement: No out-of-sequence changes
Source: R03 with A15. The effective date SHALL NOT be earlier than the effective date of the latest version; otherwise the response is 422 EFFECTIVE_DATE_OUT_OF_SEQUENCE. The same date is allowed.

#### Scenario: Earlier than the latest version
- **GIVEN** today is 2027-06-01 and version 2 is effective 2027-06-15
- **WHEN** the insured value is endorsed effective 2027-06-10
- **THEN** the response is 422 EFFECTIVE_DATE_OUT_OF_SEQUENCE

#### Scenario: Same date as the latest version
- **GIVEN** today is 2027-06-01 and version 2 (300,000.00, annual premium 630.00) is effective 2027-06-15
- **WHEN** the insured value is endorsed to 400,000.00 effective 2027-06-15
- **THEN** version 3 is created and the Endorsement movement amount is +105.29

### Requirement: The insured value must change
Source: R03 with A16. An endorsement with the same insured value as the latest version SHALL return 422 NO_CHANGE. An endorsement that changes the insured value but not the premium SHALL be accepted with a 0.00 movement.

#### Scenario: Same insured value
- **WHEN** the insured value is endorsed to 200,000.00
- **THEN** the response is 422 NO_CHANGE

#### Scenario: Both premiums at the minimum
- **GIVEN** an Active Office policy with insured value 50,000.00 and annual premium 150.00
- **WHEN** the insured value is endorsed to 60,000.00 within the term
- **THEN** a new version with annual premium 150.00 is created and the Endorsement movement amount is 0.00

### Requirement: Only active policies can be endorsed
Source: R03, R04. Endorsing a Cancelled or Expired policy SHALL return 422 POLICY_NOT_ACTIVE.

#### Scenario: Cancelled policy
- **GIVEN** the policy was cancelled
- **WHEN** an agent endorses it
- **THEN** the response is 422 POLICY_NOT_ACTIVE

#### Scenario: Expired policy
- **GIVEN** today is 2027-12-15
- **WHEN** an agent endorses the policy
- **THEN** the response is 422 POLICY_NOT_ACTIVE

### Requirement: Endorsement input validation
Source: R03, NFR1. All three fields SHALL be required. The new insured value SHALL be 10,000.00 to 2,000,000.00 with at most 2 decimals; the effective date SHALL be a valid date; the reason SHALL be 3 to 500 characters after trimming. Violations return 400 VALIDATION_FAILED with field errors before any business rule. Rule order: POLICY_NOT_ACTIVE, EFFECTIVE_DATE_OUT_OF_RANGE, EFFECTIVE_DATE_OUT_OF_SEQUENCE, NO_CHANGE.

#### Scenario: Insured value out of range
- **WHEN** the insured value is endorsed to 9,999.99
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `newInsuredValue`

#### Scenario: Missing reason
- **WHEN** an endorsement is submitted without a reason
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `reason`

#### Scenario: Missing effective date
- **WHEN** an endorsement is submitted without an effective date
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `effectiveDate` code REQUIRED

#### Scenario: Reason length boundaries
- **WHEN** endorsements are submitted with reasons of 2, 3, 500, and 501 characters
- **THEN** 2 gives TOO_SHORT, 3 and 500 are accepted, 501 gives TOO_LONG

### Requirement: Concurrent changes to a policy
Source: R03, R04 with A21. When two changes (endorsements or a cancellation) to the same policy are processed at the same time, exactly one SHALL be stored and the other SHALL receive 409 CONFLICT, leaving no partial version or movement.

#### Scenario: Two endorsements at once
- **WHEN** two endorsements of the same Active policy are processed at the same time
- **THEN** exactly one new version and one Endorsement movement exist, and the other request receives 409 CONFLICT

#### Scenario: Endorsement and cancellation at once
- **WHEN** an endorsement and a cancellation of the same Active policy are processed at the same time
- **THEN** exactly one of them is stored and the other request receives 409 CONFLICT
