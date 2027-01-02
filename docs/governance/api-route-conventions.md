# API Route, Operation, and Swagger Conventions

## Purpose

Keep HTTP contracts predictable, sortable in Swagger, and stable across generated clients.

## Route Rules

- Prefix APIs with the versioned base, such as `/api/v1`.
- Use lowercase kebab-case path segments.
- Use plural nouns for collections and IDs for individual resources.
- Use singular names only for a singleton or current state.
- Nest a resource only when the parent aggregate owns or scopes it.
- Express CRUD and ordinary state updates with HTTP methods rather than verbs in paths.
- Use action suffixes only for workflows that cannot be represented accurately as a
  resource or state subresource.
- Put pagination, filtering, sorting, and ordinary alternate lookups in query parameters.
- Do not use `/paginated`, `/by-key`, or `/by-curi` as route organization.
- Use `my` and `our` only to express owner or tenant authorization scope.
- Do not add artificial path prefixes merely to influence Swagger sorting.

Examples:

```text
GET  /api/v1/my/chat-sessions
GET  /api/v1/my/chat-sessions/{id}
GET  /api/v1/capacity
GET  /api/v1/capacity/plan
GET  /api/v1/capacity/resolution
POST /api/v1/capacity/resolutions
```

## OpenAPI and Generated Clients

- Give every operation an unambiguous `WithName(...)` used by NSwag.
- Tag every operation by stable domain family, such as Chat, Capacity, Currency, Setup, or
  Marketplace.
- Sort Swagger tags and operations alphabetically in the UI.
- Do not rename an operation only to make Swagger grouping work.
- Regenerate the full existing NSwag client after contract changes; never hand-edit generated
  client code.
- Treat route changes as breaking API-contract changes and complete client regeneration,
  consumer update, build, and test validation before release.

## UI Routes

UI routes may mirror resource hierarchy when useful:

```text
/capacity
/capacity/plan
/capacity/resolution
```

Do not create separate top-level route words solely to improve visual sorting.

## Current Migration

| Previous | Current |
| --- | --- |
| `/my/chat/ChatSessions` and `/my/chat/Paginated` | `/my/chat-sessions` |
| `/my/messages/Paginated` | `/my/chat-messages` |
| `/playbooks/by-key/{key}` | `/playbooks/{key}` |

The existing `WithName(...)` operation IDs remain stable so the method-level client contract
changes only after the generated client is refreshed.

