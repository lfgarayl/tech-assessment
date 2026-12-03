# Spec Delta

## Purpose

Turns a valid quote into a policy exactly once, carrying the quote's premium, dating the term, and recording the first premium movement.

## ADDED Requirements

### Requirement: Issue a policy from a valid quote
Source: R02. An agent SHALL issue a policy from an Open quote. The policy takes the quote's business, insured value, and annual premium; its term follows the premium-rating term rules; it starts as version 1 and status Active; and an Issue movement of +annual premium is recorded.

#### Scenario: Policy issued
- **GIVEN** today is 2026-12-10 and quote Q-2026-000001 is Open (Blue Fern Café, RetailShop, 200,000.00, start 2026-12-15, premium 420.00, created by "ana")
- **WHEN** agent "luis" issues a policy from Q-2026-000001
- **THEN** the response is 201 with policy NGC-2026-000001, status Active, term 2026-12-15 to 2027-12-14, insured value 200,000.00, annual premium 420.00
- **AND** version 1 is effective 2026-12-15 with insured value 200,000.00 and annual premium 420.00
- **AND** one movement is recorded: type Issue, effective 2026-12-15, amount +420.00, by "luis", reason "Issued from quote Q-2026-000001"
- **AND** the quote's status becomes Issued with a reference to NGC-2026-000001

#### Scenario: Issue on the last valid day
- **GIVEN** a quote created on 2026-12-01 with start date 2026-12-31, status Open
- **WHEN** it is issued on 2026-12-31
- **THEN** the policy is created

### Requirement: Expired quote cannot be issued
Source: R02. Issuing a quote after its validity SHALL return 422 QUOTE_EXPIRED and create no policy.

#### Scenario: Issue one day after validity
- **GIVEN** a quote created on 2026-12-01
- **WHEN** it is issued on 2027-01-01
- **THEN** the response is 422 QUOTE_EXPIRED and no policy exists for it

### Requirement: A quote becomes at most one policy
Source: R02. Issuing a quote that already produced a policy SHALL return 422 QUOTE_ALREADY_ISSUED. When two issue requests for the same quote run concurrently, exactly one policy SHALL be created and the other request fails with 409 CONFLICT or 422 QUOTE_ALREADY_ISSUED (A21).

#### Scenario: Second issue
- **GIVEN** quote Q-2026-000001 was issued as NGC-2026-000001
- **WHEN** an agent issues Q-2026-000001 again
- **THEN** the response is 422 QUOTE_ALREADY_ISSUED

#### Scenario: Concurrent issue
- **WHEN** two issue requests for the same Open quote are processed at the same time
- **THEN** exactly one policy exists for that quote and the other request receives 409 CONFLICT or 422 QUOTE_ALREADY_ISSUED

### Requirement: Review must be approved before issue
Source: R07. Issuing a PendingReview or Rejected quote SHALL return 422 QUOTE_REVIEW_REQUIRED and create no policy.

#### Scenario: Pending review
- **WHEN** an agent issues a PendingReview quote
- **THEN** the response is 422 QUOTE_REVIEW_REQUIRED

#### Scenario: Rejected
- **WHEN** an agent issues a Rejected quote
- **THEN** the response is 422 QUOTE_REVIEW_REQUIRED

#### Scenario: Approved
- **GIVEN** a quote that required review and was approved, still within validity
- **WHEN** an agent issues it
- **THEN** the policy is created

### Requirement: No backdated cover
Source: R02 with A10. Issuing a quote whose start date is before today SHALL return 422 QUOTE_START_DATE_PASSED; the agent must create a new quote.

#### Scenario: Start date passed
- **GIVEN** a quote created on 2026-12-01 with start date 2026-12-01
- **WHEN** it is issued on 2026-12-02
- **THEN** the response is 422 QUOTE_START_DATE_PASSED

#### Scenario: Start date is today
- **GIVEN** a quote created on 2026-12-01 with start date 2026-12-05
- **WHEN** it is issued on 2026-12-05
- **THEN** the policy is created

### Requirement: Issue error precedence
Source: R02. The issue error SHALL follow the quote's status (quote-management precedence), so the error always agrees with the status the agent sees: Issued → QUOTE_ALREADY_ISSUED, Rejected → QUOTE_REVIEW_REQUIRED, Expired → QUOTE_EXPIRED, PendingReview → QUOTE_REVIEW_REQUIRED, Open with a past start date → QUOTE_START_DATE_PASSED.

#### Scenario: Rejected and expired
- **GIVEN** a Rejected quote created on 2026-12-01
- **WHEN** it is issued on 2027-01-05
- **THEN** the response is 422 QUOTE_REVIEW_REQUIRED

#### Scenario: Pending review and expired
- **GIVEN** a quote created on 2026-12-01 that requires review and has no decision
- **WHEN** it is issued on 2027-01-05
- **THEN** the response is 422 QUOTE_EXPIRED
