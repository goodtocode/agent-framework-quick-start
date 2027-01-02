# Human and Application Roles

## Human Roles

The template uses one concise, hierarchical role family:

| Role | Scope |
| --- | --- |
| `Administrator` | Organization and privileged product administration. |
| `Contributor` | Create and update authorized product content, plus Member/Reader capabilities. |
| `Member` | Normal product operation, plus Reader capabilities. |
| `Reader` | Read-only access to authorized product information. |

Hierarchy:

```text
Administrator > Contributor > Member > Reader
```

## Application Roles

- `Automation`: CI/CD and E2E automation.

Application roles are machine identities and are not substitutes for human product roles.

Legacy `AssetViewer`, `AssetEditor`, `AssetOwner`, `AssetAdmin`, `Asset.Admin`, and
`Asset.Automation` names are not part of the current model.

