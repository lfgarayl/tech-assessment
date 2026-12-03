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
