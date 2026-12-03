# Spec Delta

## Purpose

Flags high-exposure quotes so that a second agent reviews them before a policy can be issued, makes the rule and its reasons visible to agents, and keeps the rule changeable through configuration.

## ADDED Requirements

### Requirement: Review rule evaluation
Source: R07. When a quote is created, the system SHALL require review if the insured value is strictly above 1,000,000.00 (reason HIGH_INSURED_VALUE), or if the business type is Restaurant or Workshop and the insured value is strictly above 750,000.00 (reason HIGH_HAZARD_TRADE) (A22). A quote may have both reasons.

#### Scenario: At the general threshold, no review
- **WHEN** a quote is created for Office with insured value 1,000,000.00
- **THEN** the quote's status is Open and it has no review reasons

#### Scenario: Above the general threshold
- **WHEN** a quote is created for Office with insured value 1,000,000.01
- **THEN** the quote's status is PendingReview with reason HIGH_INSURED_VALUE and annual premium 1,320.00

#### Scenario: Hazardous trade at its threshold, no review
- **WHEN** a quote is created for Restaurant with insured value 750,000.00
- **THEN** the quote's status is Open and it has no review reasons

#### Scenario: Hazardous trade above its threshold
- **WHEN** a quote is created for Restaurant with insured value 750,000.01
- **THEN** the quote's status is PendingReview with reason HIGH_HAZARD_TRADE and annual premium 2,805.00

#### Scenario: Non-hazardous trade between the thresholds
- **WHEN** a quote is created for RetailShop with insured value 900,000.00
- **THEN** the quote's status is Open and it has no review reasons

#### Scenario: Both reasons
- **WHEN** a quote is created for Workshop with insured value 1,500,000.00
- **THEN** the quote's status is PendingReview with reasons HIGH_INSURED_VALUE and HIGH_HAZARD_TRADE and annual premium 7,425.00

### Requirement: Review visible to the agent
Source: R07. Every quote response SHALL state whether review is required, each reason as a code and a message, and the review decision once taken. Messages are fixed when the quote is created, using the thresholds then in force. The current rule SHALL be readable from the API so the UI can explain it.

#### Scenario: General threshold message
- **WHEN** an agent reads an Office quote of 1,000,000.01 created under the default rule
- **THEN** its reason is code HIGH_INSURED_VALUE with message "Insured values above 1,000,000.00 require review."

#### Scenario: Hazardous trade message
- **WHEN** an agent reads a Restaurant quote of 750,000.01 created under the default rule
- **THEN** its reason is code HIGH_HAZARD_TRADE with message "Restaurant quotes above 750,000.00 require review (hazardous trade)."

#### Scenario: Message keeps the threshold applied at creation
- **GIVEN** an Office quote of 1,000,000.01 was created under a general threshold of 1,000,000.00
- **WHEN** the threshold is changed to 800,000.00 and the quote is read again
- **THEN** its message still reads "Insured values above 1,000,000.00 require review."

#### Scenario: Current rule readable
- **WHEN** the UI requests the reference data
- **THEN** the response includes the general threshold 1,000,000.00, the hazardous trades Restaurant and Workshop, and the hazardous threshold 750,000.00

### Requirement: Approve or reject a quote under review
Source: R07. An agent SHALL approve or reject a PendingReview quote with a reason of 3 to 500 characters. The decision records the agent, the time, and the reason. Approval makes the quote Open; rejection makes it Rejected. Approval does not extend the validity (A23).

#### Scenario: Approval by a second agent
- **GIVEN** quote Q-2026-000005 was created by "ana" and is PendingReview
- **WHEN** agent "luis" approves it with reason "Sprinklers verified on site"
- **THEN** the quote's status is Open and the decision shows Approved, "luis", the time, and the reason

#### Scenario: Rejection
- **GIVEN** quote Q-2026-000005 is PendingReview
- **WHEN** agent "luis" rejects it with reason "No fire inspection certificate"
- **THEN** the quote's status is Rejected

#### Scenario: Approval keeps the original validity
- **GIVEN** a PendingReview quote created on 2026-12-01
- **WHEN** it is approved on 2026-12-20
- **THEN** it is still valid until 2026-12-31

#### Scenario: Missing reason
- **WHEN** an agent approves a PendingReview quote with an empty reason
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `reason`

#### Scenario: Concurrent decisions
- **WHEN** two agents (neither the creator) decide the same PendingReview quote at the same time
- **THEN** exactly one decision is stored and the other request receives 409 CONFLICT or 422 QUOTE_NOT_PENDING_REVIEW

### Requirement: Four-eyes review
Source: R07. The agent who decides a review SHALL be different from the agent who created the quote; otherwise the response is 422 SELF_APPROVAL_NOT_ALLOWED (A23). Agent names SHALL be compared ignoring case and surrounding spaces. The four-eyes check applies only to a PendingReview quote; for any other status the status error of "Decision only on quotes pending review" is returned instead.

#### Scenario: Creator tries to approve
- **GIVEN** quote Q-2026-000005 was created by "ana" and is PendingReview
- **WHEN** agent "ana" approves it
- **THEN** the response is 422 SELF_APPROVAL_NOT_ALLOWED and the quote stays PendingReview

#### Scenario: Creator with a different case
- **GIVEN** quote Q-2026-000005 was created by "ana" and is PendingReview
- **WHEN** agent " Ana " approves it
- **THEN** the response is 422 SELF_APPROVAL_NOT_ALLOWED

#### Scenario: Creator decides an expired quote
- **GIVEN** a quote created by "ana" with review required, now Expired
- **WHEN** agent "ana" approves it
- **THEN** the response is 422 QUOTE_EXPIRED

### Requirement: Decision only on quotes pending review
Source: R07. Approving or rejecting a quote whose status is not PendingReview SHALL return 422: QUOTE_EXPIRED if it is expired, otherwise QUOTE_NOT_PENDING_REVIEW.

#### Scenario: Quote without review
- **WHEN** an agent approves a quote with status Open
- **THEN** the response is 422 QUOTE_NOT_PENDING_REVIEW

#### Scenario: Expired quote
- **WHEN** an agent approves a quote with status Expired
- **THEN** the response is 422 QUOTE_EXPIRED

### Requirement: Configurable review rule
Source: R07. The thresholds and the list of hazardous trades SHALL come from configuration, not code. A quote SHALL keep the reasons evaluated when it was created; changing the configuration affects only new quotes.

#### Scenario: Lower general threshold applies to new quotes
- **GIVEN** the general threshold is configured as 800,000.00
- **WHEN** a quote is created for Office with insured value 900,000.00
- **THEN** the quote's status is PendingReview with reason HIGH_INSURED_VALUE

#### Scenario: Existing quotes are not re-evaluated
- **GIVEN** a quote for Office with insured value 900,000.00 was created with status Open under a threshold of 1,000,000.00
- **WHEN** the threshold is changed to 800,000.00 and the quote is read again
- **THEN** its status is still Open
