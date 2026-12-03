# Spec Delta

## Purpose

Guarantees that every premium movement says who made it, when, and why, and that past movements can never be altered, so the policy's money history is trustworthy.

## ADDED Requirements

### Requirement: Acting agent on every write
Source: NFR1 with A18. Every write request (create quote, review decision, issue, endorse, cancel) SHALL carry an `X-Agent-Name` header of 1 to 100 characters after trimming. A missing or blank header returns 400 AGENT_REQUIRED and changes nothing.

#### Scenario: Missing header
- **WHEN** an issue request is sent without the `X-Agent-Name` header
- **THEN** the response is 400 AGENT_REQUIRED and no policy is created

#### Scenario: Blank header
- **WHEN** a cancellation is sent with `X-Agent-Name` set to "   "
- **THEN** the response is 400 AGENT_REQUIRED and no movement is recorded

#### Scenario: Read requests do not need it
- **WHEN** a policy is read without the `X-Agent-Name` header
- **THEN** the response is 200

### Requirement: Movement record content
Source: NFR1. Every premium movement SHALL record its type, its policy and the policy version in force after it (a cancellation creates no version and references the latest one), its signed amount, its effective date, the timestamp when it was recorded (UTC, set by the server), the acting agent, and the reason.

#### Scenario: Recorded fields
- **GIVEN** the server clock reads 2027-06-01T09:30:00Z
- **WHEN** agent "ana" endorses a policy effective 2027-06-15 with reason "New stock"
- **THEN** the movement has type Endorsement, the new version number, its amount, effective date 2027-06-15, recorded at 2027-06-01T09:30:00Z, agent "ana", and reason "New stock"

#### Scenario: Recording time is not taken from the client
- **WHEN** a request body contains a field named `recordedAt`
- **THEN** the field is ignored and the movement's recording time is the server time

### Requirement: Movements are append-only
Source: NFR1. The API SHALL offer no operation that updates or deletes a premium movement, and the database SHALL reject any update, delete, or truncate of stored movements. Corrections are made only by recording new movements.

#### Scenario: No update or delete endpoint
- **WHEN** a PUT, PATCH, or DELETE request is sent to a policy's movements
- **THEN** the response is 404 or 405 and the movements are unchanged

#### Scenario: Database rejects an update
- **WHEN** an UPDATE statement on a stored movement is executed directly against the database
- **THEN** the database raises an error and the movement is unchanged

#### Scenario: Database rejects a delete
- **WHEN** a DELETE statement on a stored movement is executed directly against the database
- **THEN** the database raises an error and the movement still exists

#### Scenario: Database rejects a truncate
- **WHEN** a TRUNCATE statement on the movements table is executed directly against the database
- **THEN** the database raises an error and every movement still exists

### Requirement: Atomic recording
Source: NFR1, R02. A change and its premium movement SHALL be stored together or not at all: issue (policy, version 1, Issue movement, quote marked Issued), endorsement (version, movement), cancellation (status, movement).

#### Scenario: Failure leaves nothing behind
- **WHEN** storing the movement of an endorsement fails
- **THEN** no new version is stored either and the policy is unchanged
