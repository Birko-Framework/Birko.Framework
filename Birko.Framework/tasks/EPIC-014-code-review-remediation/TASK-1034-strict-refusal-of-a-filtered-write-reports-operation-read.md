---
id: TASK-1034
parent: EPIC-014
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: [CR-L419]
pr: null
github-issue: null
jira-key: null
---

# A Strict refusal of a filtered update or delete reports `Operation == "read"`

## Context

Found by [[TASK-127]]'s close-gate code review (2026-12-01, its finding 8, pre-existing; filed as CR-L419, continuing EPIC-014's CR series at low severity). In
`TenantIsolationMode.Strict` with no tenant and no all-tenants scope, the bulk wrappers' filtered
`Update(filter, …)` / `Delete(filter)` reach `EnsureTenantForStrict` through `TenantWriteFilter` → `TenantFilter`, and
`EnsureTenantForStrict` hard-codes `"read"` as the operation. So `Delete(x => x.Old)` throws
`TenantScopeRequiredException` with `Operation == "read"`, and a host that logs or maps by operation reports a read
for a delete. Same in `TenantStoreWrapper` and `AsyncTenantStoreWrapper`.

## Acceptance criteria

- [ ] A Strict refusal of a filtered update reports `Operation == "update"`, of a filtered delete `"delete"`, sync and
      async; a read or count still reports `"read"`
- [ ] A test per operation, seen red first
- [ ] `TenantFilter`'s signature (a protected virtual seam consumers may override) is unchanged, or the change is
      recorded as breaking in `CLAUDE.md` § Recent Updates

## Out of scope

- The message wording, which `TenantScopeRequiredException` keeps stable on purpose.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1034` — leave empty until then._
