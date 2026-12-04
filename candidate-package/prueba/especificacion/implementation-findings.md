# Findings outside the specification

Things noticed while implementing and testing that the specification (`openspec/changes/northgate-policy-admin/`) did not settle, plus bugs found in manual use. Each entry says who decided and what happened. AI corrections are also logged in `../../ai-log.md`.

Status values:
- **Fixed:** a bug, corrected.
- **Spec updated:** the human decided, and the spec now says it.
- **Implemented as chosen:** a reasonable reading of an open point. No spec change, but listed so a reviewer can disagree.
- **Proposed:** not built.
- **Accepted:** a known limit.

## Bugs found in manual use

| # | Finding | Where | Status |
|---|---|---|---|
| B1 | **A business-error notice could be off-screen.** The notice area sits at the top of the page. On the policy detail page the cancellation form is at the bottom, below the versions and movements tables, so after a rejected cancellation (422 EFFECTIVE_DATE_OUT_OF_RANGE) the agent saw nothing happen. The spec requires a *visible* notice (`api-errors` "Business errors shown as a clear notice"). The component tests passed because they run without layout and can't see what is on screen. Found by the human during the browser walkthrough (task 12.2). | `src/frontend/src/app/shell/notice-area.ts` | **Fixed:** the notice area is sticky at the top of the viewport, on every page |

## Usability points not covered by the spec

| # | Finding | Status |
|---|---|---|
| U1 | **Which date is "today".** Business dates use Europe/Madrid (A11). An agent in another time zone sees their own date in the date picker, so near midnight they can pick a date the API treats as yesterday. Found with B1, when Madrid had already passed midnight. Option 1: set the date fields' minimum to Madrid's date. Option 2: name the date in the message ("on or after 2026-12-04, Madrid date"). | **Accepted** (human decision): not built; listed in the README under known limits and "With more time" |
| U2 | **No reload after a 422 on Issue.** After QUOTE_ALREADY_ISSUED or QUOTE_EXPIRED the quote page shows the notice, but the stale Issue button stays until a reload. The spec requires a reload only on 409. Code review m9. | **Accepted** |
| U3 | **When search runs.** The policy search runs on Enter or the Search button, not as you type. The spec is silent. | **Implemented as chosen** |
| U4 | **POLICY_NOT_ACTIVE reloads the policy**, so the endorse and cancel forms disappear. The spec requires a reload only on 409. | **Implemented as chosen** |
| U5 | **No way back to the start page from the top bar.** Found by the human in manual use. | **Implemented (human request):** the "Northgate Cover" brand links to `/` (the new-quote page) |
| U6 | **Unclear which agent is acting.** The name field saved on blur, with no sign it had been taken. Found by the human in manual use. | **Implemented (human request):** a **Set** button (or Enter) stores the name and replaces the field with an "Acting as {name}" label; **Change** reopens it. Typing alone no longer changes the agent. The design's rule still holds: the name is entered in the top bar, kept in `localStorage`, and write actions stay disabled until it is set |
| U7 | **Insured values were plain number inputs**, hard to read at 1500000. Found by the human in manual use. | **Implemented (human decision on format):** a mask groups thousands while typing, 1,234,567.89, the same format the spec and the app's tables use; at most 2 decimals can be typed; blur completes them (250,000.00). The API still receives a plain number, and its 400 checks are unchanged |

## Rules the spec left open

| # | Finding | Status |
|---|---|---|
| R1 | **Four-eyes name comparison.** Are "Ana" and "ana" the same agent? Raised by `test-writer`. | **Spec updated** (human decision): compared ignoring case and surrounding spaces (A23, `quote-review`) |
| R2 | **Error precedence on decisions.** Which error wins when the creator decides a quote that isn't pending review? | **Spec updated** (human decision): the status error wins |
| R3 | **Wording of the hazardous-trade review message for Workshop.** The spec gives only the Restaurant text. | **Implemented as chosen:** same pattern, "{type} quotes above {threshold} require review (hazardous trade)." |
| R4 | **Order of review reasons.** | **Implemented as chosen:** HIGH_INSURED_VALUE before HIGH_HAZARD_TRADE |
| R5 | **Blank text fields.** Empty or whitespace-only gives REQUIRED; TOO_SHORT is only for non-blank text that is too short after trimming. | **Implemented as chosen** |
| R6 | **A value with two problems** (for example 5,000.005) reports only the first failing code, INVALID_FORMAT. | **Implemented as chosen** |
| R7 | **Agent names and reasons are stored trimmed.** The spec measures their length after trimming. | **Implemented as chosen** |
| R8 | **Wording of error details** for QUOTE_ALREADY_ISSUED, QUOTE_REVIEW_REQUIRED and QUOTE_START_DATE_PASSED. The frontend shows its own message per code, so this text is only a fallback. QUOTE_EXPIRED follows the contract example. | **Implemented as chosen** |
| R9 | **Malformed numbers in the path.** Anything that isn't `Q-YYYY-NNNNNN` or `NGC-YYYY-NNNNNN` returns 404 NOT_FOUND. | **Implemented as chosen** (mirrors the spec's "Malformed number in the path") |
| R10 | **An invalid status filter value** on either list returns 400 with INVALID_VALUE on `status`. | **Implemented as chosen** (field-code rule: "not in an allowed list") |
| R11 | **Search text longer than 200 characters.** The limit is in the contract only. | **Implemented as chosen:** 400 TOO_LONG on `query` |
| R12 | **Demo data.** Content and loading rules are not in the spec: one policy per status, one quote pending review, fictional names, dates relative to today, loaded only when `Seed:Enabled` is true and the database is empty. Past policies go through the domain with a past date. | **Implemented as chosen** (task 8.3) |

## Operations

| # | Finding | Status |
|---|---|---|
| O1 | **The `web` container runs nginx with its default root master process.** Only the API was required to be non-root, and it is. Code review m10. | **Accepted**; production would use `nginx-unprivileged` |
| O2 | **Test databases exhausted PostgreSQL connections** in a full run. | **Fixed:** pools released per test database (`ai-log.md` correction 16) |
