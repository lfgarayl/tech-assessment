# CLAUDE.md

Guidance for Claude Code (main session and subagents) in this repository.

## What this repository is

A technical assessment. Two parts with **different AI rules**:

- `cuestionario/` — answered by the human **without AI**. Never read, draft, edit, or suggest answers for it.
- `prueba/` — technical exercise built **with** AI assistance from a specification.
  - `prueba/ENUNCIADO.md` — the statement. **Read-only. Never edit.**
  - `prueba/especificacion/` — the specification (OpenSpec) and ADRs. Source of truth for behavior.
  - `prueba/src/backend/` — .NET 10 Web API.
  - `prueba/src/frontend/` — Angular SPA.
  - `prueba/tests/` — tests.

## Working rules

1. **The spec is the source of truth.** Implement only what `prueba/especificacion/openspec/specs/` (or the active change under `openspec/changes/`) says. If code and spec disagree, or the spec is ambiguous, stop and ask — do not invent behavior.
2. **The human commits.** Never run `git commit`, `git push`, or rewrite history. Finish each chunk of work with: the files changed, why, and a suggested commit message.
3. **Small, reviewable increments.** One task group at a time; stop for review between groups.
4. **Log AI corrections.** When AI output is found wrong, incomplete, or contradicting the spec, append an entry to `ai-log.md` (what, how it was detected, what was done).
5. **No personal or confidential data** anywhere in the repository (it will be public).

## OpenSpec

- CLI root is `prueba/especificacion/` — run `openspec` commands from that folder (it resolves the nearest `openspec/` directory upward from the current directory).
- Skills are in `.claude/skills/openspec-*`. Workflow: propose → review → apply → archive.
- Validate before handing over: `openspec validate --all --strict` (from `prueba/especificacion/`).

## Technical conventions

- **Backend:** .NET 10, ASP.NET Core Web API, EF Core + PostgreSQL (Npgsql). Runs with Docker Compose (`prueba/compose.yaml`); integration tests use Testcontainers, so Docker must be running (ADR-002). Modular monolith (ADR-001): a pure `Domain` project (rating and policy rules, no infrastructure references) plus an API organized by feature.
- **Money:** `decimal` only, 2 decimals, rounding mode as defined in the spec. Never `double`/`float`.
- **Time:** inject `TimeProvider`; never call `DateTime.Now`/`DateTime.UtcNow`/`DateOnly.FromDateTime(DateTime.Now)` in logic.
- **Errors (NFR2):** every validation and business-rule failure is returned as ProblemDetails (RFC 9457) with a stable machine-readable `code`; the frontend maps it to a user-facing message.
- **Traceability (NFR1):** premium movements are append-only — no update or delete paths.
- **Logging (ADR-006):** request and error logging live in middleware and the global exception handler, not in endpoints. Use `ILogger<T>` only (never `Console.WriteLine`); never log request or response bodies, query strings, or headers other than `X-Agent-Name`; never enable EF Core sensitive-data logging.
- **Acting agent:** `X-Agent-Name` request header (no authentication, single role).
- **Frontend:** Angular 21 (chosen over 22 because it accepts any Node >= 24.0, which is friendlier to reviewers' machines), standalone components, signals, reactive forms; HTTP client typed from the OpenAPI contract.
- **Packages:** pin Microsoft.* / EF Core / Npgsql packages to **10.x** (`dotnet add package <name> --version 10.*`). Their latest versions (11.x) target net11.0 only and fail restore with NU1202.
- **Tests:** backend xUnit; scenario names from the spec appear in test names so coverage can be traced.

## Subagents (`.claude/agents/`)

| Agent | Model | Use for |
|---|---|---|
| `spec-reviewer` | opus | Independent review of the spec, of the design and ADRs (incl. ADR format and length), or of code against the spec. Read-only. |
| `test-writer` | sonnet | Writing tests from spec scenarios before implementation. |
| `backend-dev` | sonnet | Implementing backend tasks to make tests pass. |
| `frontend-dev` | sonnet | Implementing Angular tasks against the frozen contract. |
| `checker` | haiku | Mechanical checks: build, test run, lint, format, file inventory. |

Give each subagent only the spec sections and files its task needs.
