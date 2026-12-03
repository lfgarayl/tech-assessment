# Specification — Northgate Cover

Written before the implementation, using [OpenSpec](https://github.com/Fission-AI/OpenSpec) (spec-driven workflow). Where to find each item the statement asks for:

| Statement asks for | Where |
|---|---|
| Scope (in / out) | [proposal.md](openspec/changes/northgate-policy-admin/proposal.md) — *What Changes*, *In scope*, *Out of scope* |
| Assumptions | [proposal.md](openspec/changes/northgate-policy-admin/proposal.md) — *Assumptions* A01–A25 |
| Requirements with measurable acceptance criteria | [specs/](openspec/changes/northgate-policy-admin/specs/) — one folder per capability; each requirement names its source (R01–R07, NFR1, NFR2) and has WHEN/THEN scenarios with exact values |
| Frontend–backend contract | [contract/openapi.yaml](contract/openapi.yaml), summarized in [design.md](openspec/changes/northgate-policy-admin/design.md) D9 |
| Design and architecture | [design.md](openspec/changes/northgate-policy-admin/design.md) and the ADRs in [adr/](adr/) |
| Implementation plan | [tasks.md](openspec/changes/northgate-policy-admin/tasks.md) — grouped by agent, tests before code |

## Requirement → capability map

| Statement | Capability spec |
|---|---|
| Rating rules, term | `premium-rating` |
| R01 Quote | `quote-management` |
| R02 Issue | `policy-issuance` |
| R03 Endorsement | `policy-endorsement` |
| R04 Cancellation | `policy-cancellation` |
| R05 History | `policy-history` |
| R06 Search | `policy-search` |
| R07 Review of quotes | `quote-review` (the rule, why, how to change it: see also design.md D7) |
| NFR1 Traceability | `premium-ledger` |
| NFR2 Errors | `api-errors` |

## Lifecycle

The change lives in `openspec/changes/northgate-policy-admin/` while it is being implemented. When it is finished it is archived, and its specs become the main specification in `openspec/specs/`.

Validate with `openspec validate --all --strict`, run from this folder.
