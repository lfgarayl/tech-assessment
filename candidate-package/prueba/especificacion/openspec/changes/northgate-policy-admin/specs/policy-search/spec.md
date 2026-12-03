# Spec Delta

## Purpose

Lets an agent find policies quickly by policy number or business name, narrow them by status, and page through the results.

## ADDED Requirements

### Requirement: Search by number or business name
Source: R06. A text query SHALL match policies whose number starts with the query or whose business name contains it, ignoring case (including accented letters) and surrounding spaces (A20). Accents themselves are significant: "cafe" does not match "Café". An empty query matches all policies.

#### Scenario: Case-insensitive with accented letters
- **GIVEN** a policy for "Blue Fern Café"
- **WHEN** an agent searches for "CAFÉ"
- **THEN** the result is "Blue Fern Café"

#### Scenario: Business name substring
- **GIVEN** policies for "Blue Fern Café", "Bluebird Workshop", and "Red Door Office"
- **WHEN** an agent searches for "blue"
- **THEN** the results are "Blue Fern Café" and "Bluebird Workshop"

#### Scenario: Policy number
- **GIVEN** policies NGC-2026-000001 to NGC-2026-000003
- **WHEN** an agent searches for "ngc-2026-000002"
- **THEN** the only result is NGC-2026-000002

#### Scenario: No match
- **WHEN** an agent searches for "zzz"
- **THEN** the result list is empty with totalCount 0 and totalPages 0

### Requirement: Filter by status
Source: R06. An optional status filter (Active, Cancelled, Expired) SHALL restrict the results to policies with that status at today's date, combined with the text query.

#### Scenario: Cancelled only
- **GIVEN** 3 Active policies and 1 Cancelled policy
- **WHEN** an agent filters by status Cancelled
- **THEN** the only result is the Cancelled policy

#### Scenario: Expired is evaluated at today's date
- **GIVEN** today is 2027-12-15 and an uncancelled policy whose term ended 2027-12-14
- **WHEN** an agent filters by status Expired
- **THEN** that policy is in the results

#### Scenario: Query and filter combined
- **GIVEN** "Blue Fern Café" is Active and "Bluebird Workshop" is Cancelled
- **WHEN** an agent searches for "blue" with status Active
- **THEN** the only result is "Blue Fern Café"

### Requirement: Pagination
Source: R06. Results SHALL be paginated: page number from 1 (default 1), page size from 1 to 100 (default 20), ordered by issue time, newest first. The response includes the items, page, pageSize, totalCount, and totalPages. Out-of-range paging values return 400 VALIDATION_FAILED.

#### Scenario: Last partial page
- **GIVEN** 45 policies match
- **WHEN** an agent requests page 3 with page size 20
- **THEN** the response has 5 items, totalCount 45, and totalPages 3

#### Scenario: Defaults
- **GIVEN** 45 policies match
- **WHEN** an agent searches without paging values
- **THEN** the response has page 1, page size 20, and the 20 most recently issued policies

#### Scenario: Page size too large
- **WHEN** an agent requests page size 101
- **THEN** the response is 400 VALIDATION_FAILED with a field error on `pageSize`

#### Scenario: Page beyond the last
- **GIVEN** 45 policies match
- **WHEN** an agent requests page 4 with page size 20
- **THEN** the response has 0 items, totalCount 45, and totalPages 3

### Requirement: Result fields
Source: R06. Each result SHALL include the policy number, business name, business type, status, term start and end, current insured value, and premium in force.

#### Scenario: Result row
- **GIVEN** policy NGC-2026-000001 (Blue Fern Café, RetailShop, 200,000.00, 420.00, term 2026-12-15 to 2027-12-14, Active)
- **WHEN** it appears in search results
- **THEN** the row shows exactly those values
