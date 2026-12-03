# AI Agent Operating Guide

## Purpose
This document defines how AI agents should operate in this repository to produce Version 1 implementations with minimal prompting and strong architectural compliance.

## Required Reading Order
1. `.github/copilot-instructions.md`
2. `docs/governance/architecture.md`
3. `docs/governance/coding-standards.md`
4. `docs/governance/development-workflow.md`
5. [Sprint 0 discovery and readiness guidance](../docs/governance/sprint-0-admission-gate-product-discovery.md)
6. `docs/governance/sprint-0-basic-overview.md`
7. `docs/governance/sprint-0-basic-tools.md`
8. `docs/governance/sprint-0-step-1-ontology.md`
9. `docs/governance/sprint-0-step-2-event-storming.md`
10. `docs/product/sprint-0/overview.md`
11. `docs/product/sprint-0/ontology.md`
12. `docs/product/sprint-0/user-flows.md`
13. `docs/product/features/<feature>.md`

## Agent Workflow
1. Understand architecture boundaries and allowed dependencies.
2. Understand coding and testing standards.
3. Apply discovery and readiness guidance proportionately; build epic evidence and provisional Sprint 0 assets iteratively. Preserve Sprint 0 scope and timebox intent before implementation.
4. Use ontology to stabilize canonical language and definitions.
5. Use event storming outputs to model behavior, commands, actors, and policies.
6. Use user flows and feature requirements to implement the smallest vertical slice.
7. Implement across Domain, Application, Infrastructure, and Presentation as needed.
8. Create or update automated tests.
9. Validate build, behavior, and Definition of Done.

## Agent Constraints
AI agents must never:
- Violate architecture boundaries.
- Bypass coding standards.
- Duplicate business rules across layers.
- Add undocumented dependencies.
- Start behavioral modeling when ontology terms are unresolved.
- Implement command/query handlers with direct exception throws or without the feature guard and companion validator described in `docs/governance/coding-standards.md`.

## Delivery Expectations
AI-generated changes should:
- Build successfully.
- Follow repository naming and style conventions.
- Include appropriate tests.
- Keep documentation aligned with implementation.

## Source Control Workflow
- Leave all changes local and uncommitted. Do not run `git commit`, `git push`, or open pull requests; the maintainer reviews the uncommitted diff first and then commits, pushes, and opens the PR.
- Do not create or switch branches unless asked. Summarize what changed so the diff can be reviewed.
