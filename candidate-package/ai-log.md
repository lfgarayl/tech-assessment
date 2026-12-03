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
