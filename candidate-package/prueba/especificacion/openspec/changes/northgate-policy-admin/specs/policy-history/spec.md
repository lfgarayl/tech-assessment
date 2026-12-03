# Spec Delta

## Purpose

Lets an agent open a policy and see its current status, its versions, its premium movements, and the premium currently in force, so that every number can be explained.

## ADDED Requirements

### Requirement: Policy status
Source: R05, R06. A policy SHALL report status Cancelled once a cancellation is recorded; otherwise Expired when today is after the term end; otherwise Active (A14). Expired is derived from the date and never stored.

#### Scenario: Last day of the term
- **GIVEN** an uncancelled policy with term 2026-12-15 to 2027-12-14
- **WHEN** it is read on 2027-12-14
- **THEN** its status is Active

#### Scenario: Day after the term
- **GIVEN** an uncancelled policy with term 2026-12-15 to 2027-12-14
- **WHEN** it is read on 2027-12-15
- **THEN** its status is Expired

#### Scenario: Issued but not yet started
- **GIVEN** a policy with term starting 2026-12-15
- **WHEN** it is read on 2026-12-10
- **THEN** its status is Active

### Requirement: Policy detail
Source: R05. Reading a policy by number SHALL return its number, business name and type, status, term start and end, current insured value, the premium in force (annual premium of the latest version, A19), the net premium charged (sum of all movements), the cancellation effective date if any, and the source quote number. An unknown number returns 404 NOT_FOUND.

#### Scenario: After issue and one endorsement
- **GIVEN** policy NGC-2026-000001 was issued at 420.00 and endorsed to 300,000.00 effective 2027-06-15 with movement +105.29
- **WHEN** an agent reads NGC-2026-000001
- **THEN** the current insured value is 300,000.00, the premium in force is 630.00, and the net premium charged is 525.29

#### Scenario: After cancellation
- **GIVEN** the same policy is then cancelled effective 2027-09-14 with movement −158.79
- **WHEN** an agent reads it
- **THEN** its status is Cancelled, the cancellation effective date is 2027-09-14, the premium in force is 630.00, and the net premium charged is 366.50

#### Scenario: Unknown policy
- **WHEN** an agent reads NGC-2026-999999
- **THEN** the response is 404 NOT_FOUND

### Requirement: Versions
Source: R05. The policy detail SHALL list every version in ascending order with its number, effective date, insured value, annual premium, recording timestamp, and agent.

#### Scenario: Two versions
- **GIVEN** policy NGC-2026-000001 was issued and endorsed once
- **WHEN** an agent reads it
- **THEN** it lists version 1 (effective 2026-12-15, 200,000.00, 420.00) and version 2 (effective 2027-06-15, 300,000.00, 630.00)

### Requirement: Premium movements
Source: R05, NFR1. The policy detail SHALL list every premium movement in the order recorded with its type (Issue, Endorsement, Cancellation), effective date, signed amount, recording timestamp, agent, and reason.

#### Scenario: Full movement history
- **GIVEN** policy NGC-2026-000001 was issued, endorsed effective 2027-06-15, and cancelled effective 2027-09-14
- **WHEN** an agent reads it
- **THEN** it lists three movements in this order: Issue +420.00 effective 2026-12-15; Endorsement +105.29 effective 2027-06-15; Cancellation −158.79 effective 2027-09-14, each with its agent, timestamp, and reason
