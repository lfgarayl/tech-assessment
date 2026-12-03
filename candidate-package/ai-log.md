# AI usage and corrections log

Running log kept during the technical exercise. It feeds the README sections "AI tools used" and "Corrections made to AI output".

## Tools

| Tool | Model / version | Used for |
|---|---|---|
| Claude Code (VS Code extension) | Claude Opus 5.5 (main session, spec, architecture, review) | Planning, specification, ADRs, review |
| Claude Code subagents | Sonnet 5.5 (test-writer, backend-dev, frontend-dev), Haiku 5.5 (checker) | Tests, implementation, mechanical checks |
| OpenSpec CLI | 2.3.0 | Spec-driven workflow and spec validation |

## Workflow

Each phase ends with a human review before the human commits. Subagents get only the spec sections their task needs. The reviewer agent starts from a fresh context.

## Corrections

Format: **date — phase — what the AI produced — how it was detected — what was done.**

<!-- Add entries as they happen. -->

1. **2026-12-02 — Phase 0 setup — OpenSpec `config.yaml`.** The AI wrote a spec rule containing `"Source: R03"` as an unquoted YAML list item, which YAML parses as a key/value map, so OpenSpec silently dropped all `specs` rules. **Detected:** the OpenSpec CLI warned "Rules for 'specs' must be an array of strings" when loading instructions. **Fix:** quoted the scalar; re-ran the CLI to confirm the warning is gone.
2. **2026-12-02 — Phase 1 spec — issue error precedence.** The AI's first draft of `policy-issuance` reported errors in a fixed order (ALREADY_ISSUED, REVIEW_REQUIRED, EXPIRED, START_DATE_PASSED), while `quote-management` ranks status Expired above PendingReview. A pending-review quote past its validity would then *show* Expired but *fail* with QUOTE_REVIEW_REQUIRED. **Detected:** cross-reading the two specs while drafting. **Fix:** the issue error is now derived from the quote status, with an added scenario "Pending review and expired → QUOTE_EXPIRED".
3. **2026-12-02 — Phase 1 contract — invalid OpenAPI YAML.** The AI wrote unquoted values containing `{quoteNumber}` and a comma inside YAML flow mappings, so the file did not parse; it also omitted a `summary` and the root `security` declaration. **Detected:** `redocly lint` (parse error, then 13 errors). **Fix:** quoted the values, added the summary, declared `security: []` with a comment (authentication is out of scope), added tag descriptions; lint now passes with 3 intentional warnings.
4. **2026-12-03 — Phase 1 spec — independent review.** A separate reviewer agent (Opus, fresh context, read-only) checked the spec written by the main session. It recomputed all 66 amounts, dates and day counts (all correct) and found 0 blockers, 5 major and 17 minor issues. The most important: (a) the rounding scenario "No intermediate rounding" used Workshop 612,345.00, where rounding early and late both give 3,031.11, so it could never catch the bug it was named for. It was replaced by Workshop 500,010.00 (2,475.05 vs a wrong 2,475.06). (b) A21 concurrency on policies had no scenario, and the design's concurrency token would not have detected two concurrent endorsements. (c) Group 3 tests depended on routes built in groups 6–8. (d) Field error codes had no defined meaning per rule, and unknown enum values would have failed the whole JSON body instead of producing a field error. (e) Review messages would have shown the *current* threshold on old quotes. **Fix:** all 22 findings applied across specs, design (D1, D3, D6, new D11 note, new D12 domain API), contract, and tasks; strict validation and contract lint re-run.
5. **2026-12-03 — Group 1.1 ADRs — invented check.** The first draft of ADR-004 said the group 12 check "greps for `Math.Round` outside `Money`". Task 12.1 has no such grep (it greps `DateTime.Now`, `DateTime.UtcNow`, `double`/`float`). **Detected:** checking each ADR claim that goes beyond design.md against tasks.md and the contract before handover. **Fix:** the ADR now states what 12.1 actually checks and names the exact-value scenarios as the guard for "round once".
6. **2026-12-03 — Group 1.1 ADRs (PostgreSQL rewrite) — wrong trigger semantics.** While rewriting ADR-005 for PostgreSQL, the AI wrote that triggers "hold for every role except the owner". Triggers fire for every role, owner included; the owner (or a superuser) can only disable or drop them. **Detected:** rereading the new alternatives list before handover. **Fix:** corrected the sentence; the ADR now recommends a non-owner role without UPDATE/DELETE/TRUNCATE privileges as the production control.

## Decisions changed by the human

Not corrections (the AI output was not wrong) but places where the human reviewed an AI recommendation and chose differently. Feeds the README sections "Decisions taken" and "Options discarded".

Format: **date — phase — what the AI proposed — what the human decided and why — what changed.**

1. **2026-12-03 — Group 1.1 ADRs — persistence: SQLite → PostgreSQL with Docker.** **AI proposed:** SQLite with EF Core (first drafts of design.md D2 and ADR-002), because it runs with no installation and still supports the transactions, unique indexes, and triggers the spec needs. **Human decided:** PostgreSQL run with Docker Compose, with Docker as a stated prerequisite for reviewers, to show a more robust, production-like setup. **AI's input on the choice:** it listed the trade-offs (one writer and decimal-as-text in SQLite vs. Docker being required and slower tests), and recommended running all services in containers and using Testcontainers for the integration tests; the human accepted those and keeping `BusinessNameSearch`. **Changed:** ADR-002 rewritten (SQLite kept as rejected alternative 1); ADR-001, ADR-003, ADR-004, ADR-005; design.md D1–D6, D8, D11, risks, migration plan; proposal.md impact; tasks.md 2.2–2.5, 6.1, 6.2, 9.5, 12.1, 12.2; `openspec/config.yaml`; CLAUDE.md; `backend-dev` agent. No behavior in `specs/` changed.
