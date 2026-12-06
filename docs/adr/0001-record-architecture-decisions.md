# 1. Record architecture decisions

- **Status**: Accepted
- **Date**: 2026-12-06

## Context

Stack Attack is built largely with AI agents across many short sessions (Claude Code CLI, cloud sessions, OpenCode). An agent starting a session has no memory of why earlier choices were made, so without a written record it will happily re-open settled questions or quietly contradict them. The repo is also interview material: being able to show _why_ the architecture looks the way it does matters as much as the code.

Several decisions are already made (Go for the game service, .NET for platform services, TypeSpec contracts, no gRPC) and several are open (RabbitMQ vs NATS, ASP.NET Identity vs external OIDC, TWA vs Capacitor, hosting, game rules).

## Decision

We record every significant decision as an Architecture Decision Record (ADR), in the lightweight format popularised by Michael Nygard.

- ADRs live in `docs/adr/`, named `NNNN-kebab-case-title.md`, numbered in order and never renumbered.
- A decision is "significant" when it is hard to reverse, affects more than one service or boundary, picks a technology, or settles one of the open decisions above.
- ADRs are immutable once accepted. To change a decision, write a new ADR that supersedes the old one and set the old one's status to `Superseded by NNNN`.
- An ADR is merged in the same PR as the change it justifies (or before it).
- Agents read the ADRs relevant to the area they touch before working (see `docs/agents/domain.md`) and must flag, not silently override, anything that contradicts one. `/grill-with-docs` and `/domain-modeling` write ADRs inline as decisions get made.

### Template

Copy this into a new file:

```markdown
# N. Title in the imperative

- **Status**: Proposed | Accepted | Deprecated | Superseded by NNNN
- **Date**: YYYY-MM-DD

## Context

What forces are at play? What problem are we solving, and what constraints apply?

## Decision

What we decided, stated plainly ("We will ...").

## Alternatives considered

The main options we rejected and why, in a line or two each.

## Consequences

What becomes easier, what becomes harder, and any follow-up work.
```

## Consequences

- Agents and reviewers can find the reasoning behind a choice without asking.
- Writing an ADR costs a few minutes per decision; that is cheap compared with re-arguing it.
- The ADR list doubles as a readable history of the project's architecture for interviews.
