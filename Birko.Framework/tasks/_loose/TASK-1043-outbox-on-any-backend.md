---
id: TASK-1043
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-1032]
findings: []
pr: null
github-issue: null
jira-key: null
---

# The EventBus outbox on any backend, over IStoreFactory, with its transaction limits stated

## Context

The user's decision (2026-12-02), from the store-factory survey at [[TASK-1032]]. `Birko.EventBus.Outbox.SQL` (390
lines) uses only generic store calls (`CreateAsync`, `ReadAsync`, `UpdateAsync`, `DeleteAsync` on an
`AsyncDataBaseBulkStore`), so a factory-backed outbox would run on every backend.

**The caveat that makes this more than a port:** an outbox is only correct when the message is written in the same
transaction as the business change (rule 6: a boundary is only as wide as its narrowest participant). On SQL that holds
through the ambient boundary; on a backend without multi-document transactions, or when the outbox lives in another
database, it does not, and the outbox degrades to "at least once, possibly orphaned". That must be stated, and refused
or reported where it cannot hold, not silently offered.

Consumer (measured 2026-12-02): Symbio uses the SQL outbox (`Symbio.Infrastructure/Messaging/DurableOutboxExtensions.cs`,
`Symbio.Tests.Unit/DurableOutboxTests.cs`). Its table and behaviour must keep working.

## Acceptance criteria

- [ ] A factory-backed outbox store, registered from an `IStoreFactory`
- [ ] For each backend, whether the outbox write can share the business write's transaction is measured and written
      down; where it cannot, the registration says so (refuses, or requires an explicit opt-in), per rule 55
- [ ] The outbox tests bound to it on SQLite offline and the live backends, green with `BIRKO_REQUIRE_LIVE=1`, including
      a rollback test: a rolled-back business write leaves no message, on every backend that claims it
- [ ] Symbio's existing SQL outbox table reads back unchanged, or the migration is written down; Symbio told;
      `CLAUDE.md` § Recent Updates notes it

## Out of scope

- The dispatcher and retry policy.

## Human test plan

N/A — fully covered by automated tests, unless planning finds a Symbio-visible path.

## Implementation plan

_Populated by `/tasks plan TASK-1043` — leave empty until then._
