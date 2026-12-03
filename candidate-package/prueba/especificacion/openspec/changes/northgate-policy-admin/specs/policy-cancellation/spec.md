# Spec Delta

## Purpose

Lets an agent cancel an active policy from an effective date, refunding the premium in force for the rest of the term and closing the policy to further changes.

Unless stated otherwise, scenarios use policy NGC-2026-000001: RetailShop, insured value 200,000.00, term 2026-12-15 to 2027-12-14 (365 days), annual premium 420.00, version 1, status Active.

## ADDED Requirements

### Requirement: Cancel an active policy
Source: R04. An agent SHALL cancel an Active policy with an effective date and a reason of 3 to 500 characters. The system SHALL record a Cancellation movement whose amount is the negative pro-rata of the annual premium in force for the days remaining, store the cancellation effective date, and set the status to Cancelled when the cancellation is recorded, even if the effective date is in the future (A17).

#### Scenario: Mid-term cancellation
- **GIVEN** today is 2027-06-01
- **WHEN** agent "ana" cancels the policy effective 2027-06-15 with reason "Business closed"
- **THEN** the response is 200; the policy status is Cancelled with cancellation effective date 2027-06-15
- **AND** a Cancellation movement is recorded: effective 2027-06-15, amount −210.58, by "ana", reason "Business closed"

#### Scenario: Cancellation after an endorsement uses the premium in force
- **GIVEN** today is 2027-06-01 and the policy was endorsed to 300,000.00 effective 2027-06-15 (annual premium 630.00)
- **WHEN** the policy is cancelled effective 2027-09-14
- **THEN** the Cancellation movement amount is −158.79 (92 of 365 days)

#### Scenario: Cancellation before the term starts refunds everything
- **GIVEN** today is 2026-12-10
- **WHEN** the policy is cancelled effective 2026-12-15
- **THEN** the Cancellation movement amount is −420.00

#### Scenario: Cancellation on the last day of the term
- **GIVEN** today is 2027-06-01
- **WHEN** the policy is cancelled effective 2027-12-14
- **THEN** the Cancellation movement amount is −1.15

#### Scenario: Cancellation in a 366-day term
- **GIVEN** today is 2027-08-20 and a RetailShop policy of 200,000.00 with term 2027-03-01 to 2028-02-29 (366 days) and annual premium 420.00
- **WHEN** it is cancelled effective 2027-09-01
- **THEN** the Cancellation movement amount is −208.85 (182 of 366 days)

#### Scenario: Movement references the version in force
- **GIVEN** the policy is at version 2
- **WHEN** it is cancelled
- **THEN** no new version is created and the Cancellation movement references version 2

### Requirement: Cancellation effective date rules
Source: R04 with A15. The effective date SHALL be today or later and within the term (422 EFFECTIVE_DATE_OUT_OF_RANGE), and not earlier than the effective date of the latest version (422 EFFECTIVE_DATE_OUT_OF_SEQUENCE).

#### Scenario: Effective yesterday
- **GIVEN** today is 2027-06-01
- **WHEN** the policy is cancelled effective 2027-05-31
- **THEN** the response is 422 EFFECTIVE_DATE_OUT_OF_RANGE

#### Scenario: Effective after the term end
- **GIVEN** today is 2027-06-01
- **WHEN** the policy is cancelled effective 2027-12-15
- **THEN** the response is 422 EFFECTIVE_DATE_OUT_OF_RANGE

#### Scenario: Earlier than the latest endorsement
- **GIVEN** today is 2027-06-01 and version 2 is effective 2027-06-15
- **WHEN** the policy is cancelled effective 2027-06-10
- **THEN** the response is 422 EFFECTIVE_DATE_OUT_OF_SEQUENCE

### Requirement: Only active policies can be cancelled
Source: R04. Cancelling a Cancelled or Expired policy SHALL return 422 POLICY_NOT_ACTIVE and record no movement.

#### Scenario: Cancel twice
- **GIVEN** the policy was cancelled effective 2027-06-15
- **WHEN** an agent cancels it again
- **THEN** the response is 422 POLICY_NOT_ACTIVE and the policy still has exactly one Cancellation movement

#### Scenario: Cancel an expired policy
- **GIVEN** today is 2027-12-15
- **WHEN** an agent cancels the policy
- **THEN** the response is 422 POLICY_NOT_ACTIVE

### Requirement: Cancellation input validation
Source: R04, NFR1. A valid effective date and a reason of 3 to 500 characters after trimming SHALL be provided (same field codes as endorsements); otherwise the response is 400 VALIDATION_FAILED with field errors, before any business rule is checked. Business rules are checked in this order: POLICY_NOT_ACTIVE, EFFECTIVE_DATE_OUT_OF_RANGE, EFFECTIVE_DATE_OUT_OF_SEQUENCE.

#### Scenario: Missing reason
- **WHEN** a cancellation is submitted without a reason
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `reason`
