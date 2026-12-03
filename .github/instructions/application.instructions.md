# Application Layer Instructions

## Scope
Applies to `src/Core.Application/`.

## Rules
- Implement use cases with clear request/response boundaries.
- Orchestrate domain behavior; do not move core business rules out of domain.
- Prefer async APIs end-to-end for I/O operations.
- Use validation before command/query execution.
- Put each request and its handler in a `*Command.cs` or `*Query.cs` file and its `*CommandValidator.cs` or `*QueryValidator.cs` beside it. Use the existing `Goodtocode.Validation` pipeline and `SecuredValidator<T>` for user-scoped requests.
- Derive user-scoped requests from `UserScopedRequest` or the appropriate existing derived base; inject identity through the mediator pipeline. Use feature guards for handler invariants and authorization; do not duplicate mediator validation with a request `Validate()` method.
- Place invariant, authorization, and error guards in the feature's `*Guard.cs`; handlers must call guards rather than throwing exceptions directly. Keep ordinary outcome branching in the handler.
- Preserve authorization semantics and ensure verified identity is injected and authorized before secured validation; test both direct handler and pipeline paths where relevant.
- Keep handlers focused, deterministic, and testable.

## Dependencies
- Allowed: Core.Domain abstractions/models and shared application contracts.
- Forbidden: direct dependencies on Presentation types or EF-specific details.

## AI Output Expectations
- Implement vertical slices per feature.
- Return clear error outcomes.
- Add unit/integration tests for handlers and pipelines.
