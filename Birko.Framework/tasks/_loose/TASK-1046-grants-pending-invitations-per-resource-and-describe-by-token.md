---
id: TASK-1046
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-1042]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Grants: list a resource's pending invitations, and describe an invitation by its raw token

## Context

Asked for by Presenter (its TASK-062, sharing a deck by invitation). The user's decision on 2026-12-02 was to file
this task and build it later. Presenter's share feature waits on it.

What Birko.Security.Grants has today (checked 2026-12-02):
- `IInvitationStore` has `GetByTokenHashAsync` and `ListPendingForEmailAsync`.
- `IInvitationService` has `CreateAsync` and `RevokeAsync`.
- `TokenHasher` is `internal`.

That leaves two gaps:
- **A.** Nothing lists the pending invitations for one resource. A share dialog that shows who has access (grants
  through `IGrantService.ListGranteesAsync`, plus pending invitations) cannot be built.
- **B.** Nothing reads an invitation's state from the raw link token without redeeming it. An invitation page cannot
  say "expired / already used / revoked" before sign-in. A consumer cannot hash the token itself (the hasher is
  internal), and reading the store directly would go around Grants.

## Acceptance criteria

- [x] A: `IInvitationStore.ListPendingForResourceAsync(resourceType, resourceId, tenantGuid, now)` (default method) and
      `IInvitationService.ListPendingForResourceAsync(resourceType, resourceId, tenantGuid)` returning
      `PendingInvitationEntry(Invitation, IsTypeWide)`: on the resource or type-wide, in tenant scope, as
      `ListGranteesAsync`. Served by the new index `IX_BirkoInvitations_Resource` (ResourceType, ResourceId).
- [x] B: `IInvitationService.DescribeAsync(token)` returns `InvitationDescription(State, ResourceType, ResourceId, Role,
      TenantGuid, ExpiresAt)` or null (unknown or blank token); `InvitationState` Pending / Expired / Redeemed / Revoked,
      revoked over redeemed over expired. Redeems nothing.
- [x] Decided with the user (2026-12-06): the listing checks no caller, like `ListGranteesAsync` (the host gates the
      dialog); the description reveals the state and what is offered, never the email, the inviter or the hash.
- [x] Tests: `Task1046InvitationLookupTests` (11 tests, 13 cases) and a contract test on every backend; Recent Updates. Presenter: no session running on 2026-12-06, so not told yet; its TASK-062 already depends on this task.

## Out of scope

- Presenter's share UI (its TASK-062).

## Human test plan

N/A at the framework level. Presenter's TASK-062 human test exercises both through its share dialog and invitation
page.

## Implementation plan

_Populated by `/tasks plan TASK-1046` — leave empty until then._

## Done (2026-12-06), signed off by the user

Measured on all nine backends that can hold grants (InMemory, SQLite, PostgreSQL, MySQL, SQL Server, MongoDB, RavenDB,
Elasticsearch, Cosmos DB), live on Docker: the first run found SQL Server and MySQL refusing the new index, because
`Invitation.ResourceType` was unbounded (`nvarchar(max)` / `longtext`); it is now `[MaxLength(255)]` like
`ResourceGrant.ResourceType`. A `BirkoInvitations` table either of them created earlier needs that type change; no
consumer has one (Presenter runs SQLite). Grants.Tests 199/199, Grants.Stores.Tests 69/69 live, Health.Security.Grants
5/5; the framework solution and Presenter build.
