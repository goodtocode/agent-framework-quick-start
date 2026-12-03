# Project Guide: Web API

## Purpose
Define standards for ASP.NET Core Web API implementation.

## Standards
- Use versioned, resource-oriented routes: lowercase kebab-case plural nouns for collections and IDs for individual resources. Singular nouns are appropriate for a singleton or its current state; hyphens separate words, not HTTP verbs.
- Express reads and writes with HTTP methods. Prefer a named subresource for an operation's resulting state; use an action route only when a resource model would misrepresent the operation.
- Keep controllers/endpoints thin: bind HTTP inputs, invoke the application request, and map outcomes to HTTP status codes and ProblemDetails. Authentication, protocol authorization, and transport-specific token acquisition belong to the host; business authorization, validation, and workflows must also be enforced in Application for non-HTTP hosts.
- Keep reusable integration and proof-verification adapters in Infrastructure, not the Web API host. Each host composes its own identity and transport adapters.
- Maintain OpenAPI metadata and contract clarity.
- Use ProblemDetails for standardized errors.
- Keep DTOs and contracts explicit.
- Plan API versioning strategy when introducing breaking changes.
- Keep NSwag/OpenAPI generation aligned with contracts.
- Web UI calls its own presentation API using the NSwag-generated client and DTOs; regenerate it after contract changes rather than handcrafting HTTP or serialization. Identity-provider traffic is the authentication exception; other APIs are accessed by the backend.

## Testing
- Add endpoint tests for success, validation, and error scenarios.
