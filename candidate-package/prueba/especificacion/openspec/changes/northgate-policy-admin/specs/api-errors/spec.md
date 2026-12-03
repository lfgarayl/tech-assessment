# Spec Delta

## Purpose

Gives every validation and business-rule failure one consistent, machine-readable shape in the API, and makes the frontend turn it into a message the agent understands next to where the problem is.

## ADDED Requirements

### Requirement: One error format
Source: NFR2 with A24. Every error response SHALL use media type `application/problem+json` with `type`, `title`, `status`, `detail`, `code` (stable, upper snake case), and `traceId`, all always present. Validation errors SHALL also include `errors`: a map from request field name (as sent in JSON, or the header name) to a list of `{ code, message }`.

#### Scenario: Validation error shape
- **WHEN** a quote is created with insured value 5,000.00
- **THEN** the response is 400 with content type `application/problem+json`, `code` VALIDATION_FAILED, and `errors.insuredValue` containing an entry with code OUT_OF_RANGE and a message naming the allowed range

#### Scenario: Business-rule error shape
- **WHEN** an expired quote is issued
- **THEN** the response is 422 with content type `application/problem+json`, `code` QUOTE_EXPIRED, and a `detail` that states the date the quote expired

### Requirement: Status codes by error kind
Source: NFR2 with A24. The API SHALL use 400 for malformed or invalid input (VALIDATION_FAILED, AGENT_REQUIRED), 404 for unknown resources and unknown routes (NOT_FOUND), 405 for a known route called with an unsupported method (METHOD_NOT_ALLOWED), 409 for concurrency conflicts (CONFLICT), 422 for business-rule violations, and 500 for unexpected errors (INTERNAL_ERROR). Errors produced by the framework itself SHALL use the same Problem Details format.

#### Scenario: Unknown policy
- **WHEN** an agent endorses NGC-2026-999999
- **THEN** the response is 404 with `code` NOT_FOUND

#### Scenario: Unknown quote on issue
- **WHEN** an agent issues a policy from quote Q-2026-999999
- **THEN** the response is 404 with `code` NOT_FOUND

#### Scenario: Unknown quote on review decision
- **WHEN** an agent approves quote Q-2026-999999
- **THEN** the response is 404 with `code` NOT_FOUND

#### Scenario: Malformed number in the path
- **WHEN** an agent reads policy "ABC"
- **THEN** the response is 404 with `code` NOT_FOUND

#### Scenario: Unknown route
- **WHEN** a request is sent to `/api/unknown`
- **THEN** the response is 404 with content type `application/problem+json` and `code` NOT_FOUND

#### Scenario: Wrong content type
- **WHEN** a quote is created with a body sent as `text/plain`
- **THEN** the response is 400 with content type `application/problem+json` and `code` VALIDATION_FAILED

#### Scenario: Malformed JSON
- **WHEN** a request body is not valid JSON
- **THEN** the response is 400 with `code` VALIDATION_FAILED

#### Scenario: Unexpected error hides internals
- **WHEN** an unexpected exception occurs while handling a request
- **THEN** the response is 500 with `code` INTERNAL_ERROR and a `traceId`, and contains no stack trace or exception message

### Requirement: Error code catalogue
Source: NFR2. The business-rule codes SHALL be exactly those listed in the contract: QUOTE_EXPIRED, QUOTE_ALREADY_ISSUED, QUOTE_REVIEW_REQUIRED, QUOTE_START_DATE_PASSED, QUOTE_NOT_PENDING_REVIEW, SELF_APPROVAL_NOT_ALLOWED, POLICY_NOT_ACTIVE, EFFECTIVE_DATE_OUT_OF_RANGE, EFFECTIVE_DATE_OUT_OF_SEQUENCE, NO_CHANGE. Field error codes SHALL be REQUIRED, OUT_OF_RANGE, TOO_SHORT, TOO_LONG, INVALID_VALUE, INVALID_FORMAT.

#### Scenario: Codes are stable
- **WHEN** the same rule is violated twice with different inputs
- **THEN** both responses carry the same `code`; only `detail` differs

### Requirement: Field error code per validation rule
Source: NFR2. Each field validation failure SHALL carry one code: REQUIRED (missing), TOO_SHORT or TOO_LONG (text length after trimming), OUT_OF_RANGE (number or date outside its range), INVALID_VALUE (not in an allowed list), INVALID_FORMAT (unparseable date, more than 2 decimals). Field limits are those of each capability and the contract. Effective dates outside the term are business rules (422).

#### Scenario: Missing field
- **WHEN** a quote is created without `businessName`
- **THEN** `errors.businessName` contains code REQUIRED

#### Scenario: Start date outside the window
- **WHEN** a quote is created with a start date 61 days ahead
- **THEN** `errors.startDate` contains code OUT_OF_RANGE

#### Scenario: Too many decimals
- **WHEN** a quote is created with insured value 50,000.005
- **THEN** `errors.insuredValue` contains code INVALID_FORMAT

#### Scenario: Unknown business type is a field error
- **WHEN** a quote is created with business type "Warehouse"
- **THEN** the response is 400 VALIDATION_FAILED and `errors.businessType` contains code INVALID_VALUE

#### Scenario: Unparseable date
- **WHEN** a quote is created with start date "15/12/2026"
- **THEN** the response is 400 VALIDATION_FAILED and `errors.startDate` contains code INVALID_FORMAT

#### Scenario: Name too short and too long
- **WHEN** quotes are created with business name " A " and with a 201-character business name
- **THEN** `errors.businessName` contains TOO_SHORT and TOO_LONG respectively

#### Scenario: Agent name too long
- **WHEN** a write request carries an `X-Agent-Name` of 101 characters
- **THEN** the response is 400 VALIDATION_FAILED and `errors["X-Agent-Name"]` contains code TOO_LONG

#### Scenario: Malformed number in a query parameter
- **WHEN** policies are searched with page "abc"
- **THEN** the response is 400 VALIDATION_FAILED and `errors.page` contains code INVALID_FORMAT

#### Scenario: Missing insured value
- **WHEN** a quote is created without `insuredValue`
- **THEN** `errors.insuredValue` contains code REQUIRED

#### Scenario: Page size too large
- **WHEN** policies are searched with page size 101
- **THEN** `errors.pageSize` contains code OUT_OF_RANGE

### Requirement: Requests and errors are logged
Source: NFR2 with A25. The API SHALL write one structured log entry per request with method, route pattern, status code, duration, acting agent (when the header is present), error `code` (when the response is an error), and the `traceId` of the response. It SHALL write one Error entry, carrying the same `traceId` and the exception, for every unexpected error. It SHALL NOT log request or response bodies.

#### Scenario: Unexpected error is logged with its trace id
- **WHEN** an unexpected exception occurs while handling a request
- **THEN** an Error log entry contains the exception and a `TraceId` equal to the `traceId` in the 500 response

#### Scenario: One entry per request
- **WHEN** agent "ana" sends a write request that succeeds with 201 and a `Location` header
- **THEN** exactly one request log entry is written, with the method, the route pattern, status 201, agent "ana", the `Location`, a duration, and the request's trace id

#### Scenario: Rejected attempt is logged
- **WHEN** agent "ana" sends a request that is rejected with 422 and code QUOTE_EXPIRED
- **THEN** the request log entry has status 422, error code QUOTE_EXPIRED, and agent "ana"

#### Scenario: Bodies are not logged
- **WHEN** a request body contains the business name "Café Central"
- **THEN** no log entry written for that request contains "Café Central"

### Requirement: Field errors shown at the field
Source: NFR2. The frontend SHALL show each field error from the API next to the matching form field, keep the values the agent typed, and not show those errors as a generic failure.

#### Scenario: Insured value out of range on the quote form
- **WHEN** the agent submits the quote form with insured value 5,000 and the API answers VALIDATION_FAILED for `insuredValue`
- **THEN** the message "Insured value must be between 10,000.00 and 2,000,000.00" is shown under the insured value field and the form keeps the typed values

### Requirement: Business errors shown as a clear notice
Source: NFR2. The frontend SHALL show business-rule errors in a visible notice with a message mapped from `code` that says what happened and what the agent can do; for an unknown code it SHALL show the API's `detail`. Network failures and 500 errors SHALL show a generic retry message with the `traceId`.

#### Scenario: Issuing an expired quote
- **WHEN** the agent clicks Issue and the API answers QUOTE_EXPIRED
- **THEN** a notice says the quote has expired and that a new quote is needed

#### Scenario: Self approval
- **WHEN** the agent approves their own quote and the API answers SELF_APPROVAL_NOT_ALLOWED
- **THEN** a notice says that another agent must review this quote

#### Scenario: Server error
- **WHEN** the API answers 500 with traceId "abc123"
- **THEN** a notice says something went wrong, invites a retry, and shows reference "abc123"

#### Scenario: Unknown code falls back to detail
- **WHEN** the API answers 422 with a code the frontend does not know and detail "Some rule failed"
- **THEN** the notice shows "Some rule failed"

#### Scenario: Network failure
- **WHEN** the API cannot be reached
- **THEN** a notice says the server could not be reached and invites a retry

#### Scenario: Concurrent change
- **WHEN** the API answers 409 CONFLICT
- **THEN** a notice says someone else changed this record, and the page reloads the latest data

#### Scenario: Start date passed on issue
- **WHEN** the agent clicks Issue and the API answers QUOTE_START_DATE_PASSED
- **THEN** a notice says the quote's start date has passed and that a new quote is needed
