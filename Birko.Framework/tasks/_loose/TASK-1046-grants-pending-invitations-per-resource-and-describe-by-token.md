---
id: TASK-1046
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] A: a way to list a resource's pending invitations (not redeemed, not revoked, not expired at `now`), for
      example `IInvitationStore.ListPendingForResourceAsync(resourceType, resourceId, now)` with a default
      implementation, served by an index on the factory stores (`GrantStoreIndexes`).
- [ ] B: a way to describe an invitation from its raw token without redeeming it, for example
      `IInvitationService.DescribeAsync(token)`, returning the invitation (or none) and its state: pending, expired,
      redeemed or revoked. It never reveals more than the link's holder may know.
- [ ] Decide with the user at planning whether the listing is authorised (the caller must be able to share the
      resource) and what B may reveal to an anonymous caller.
- [ ] Tests on the factory stores on every backend (TASK-1042's contract), Recent Updates entry, Presenter told.

## Out of scope

- Presenter's share UI (its TASK-062).

## Human test plan

N/A at the framework level. Presenter's TASK-062 human test exercises both through its share dialog and invitation
page.

## Implementation plan

_Populated by `/tasks plan TASK-1046` — leave empty until then._
