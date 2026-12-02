---
id: TASK-1048
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-1023, TASK-1042, TASK-1047]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A backend-neutral index declaration on models, created through `IIndexingStoreFactory`

## Context

Filed at the user's request (2026-12-02), from the question at [[TASK-1047]] of which SQL attributes belong in
Birko.Data.Models.
- `IndexedField`, `UniqueField` and `CompositeIndex` are the only SQL attributes with a backend-neutral meaning that .NET
  has no equivalent for. Indexes exist on every backend, and `IIndexingStoreFactory.EnsureIndexesAsync` (TASK-1023)
  already creates them on SQL and MongoDB.
- Today a store-factory model declares its indexes in code: `GrantStoreIndexes`, the OAuth stores'
  `OAuthServerStoreIndexes`. A model cannot say it once and have every backend honour it.

## Acceptance criteria

- [ ] Decide with the user: the attribute shape (per property, composite, unique, partial), where it lives
      (Birko.Data.Models), and whether the SQL `IndexedField` / `UniqueField` / `CompositeIndex` become aliases of it as
      `[UtcField]` did, or stay.
- [ ] A factory-level "ensure the declared indexes" (one producer) on every backend that implements
      `IIndexingStoreFactory`, with a backend that cannot honour a declaration refusing or reporting it, never ignoring it
      (rule 55).
- [ ] The existing code-declared index sets (Grants, OAuth) are either expressed through it or left with a reason.

## Out of scope

- Index migrations across schema changes (renames, drops).

## Human test plan

N/A — covered by tests on each backend.

## Implementation plan

_Populated by `/tasks plan TASK-1048` — leave empty until then._
