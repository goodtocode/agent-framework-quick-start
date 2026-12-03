# Presentation Web API Instructions

## Scope
Applies to `src/Presentation.Api/`.

## Rules
- Expose stable REST endpoints with clear resource naming.
- Delegate business execution to Application layer.
- Limit endpoints to HTTP binding, authentication/transport authorization, mediator dispatch, and response mapping. Enforce business authorization and workflows in Application for every host.
- Use kebab-case plural resource collections, singular singleton state, and HTTP methods; use action routes only when a resource would misrepresent the operation.
- Use ProblemDetails for error responses.
- Keep API contracts explicit and version-friendly.
- Keep OpenAPI metadata accurate.

## Dependencies
- Allowed: Application services/handlers, shared contracts.
- Forbidden: business logic embedded in controllers/endpoints; direct SQL access.

## AI Output Expectations
- Validate inputs.
- Return correct status codes.
- Add/update API tests for endpoints and error paths.
