---
id: TASK-1173
parent: null
status: todo
priority: P3
assignee: ai
created: 2026-12-31
depends-on: []
blocks: []
findings: []
---

# RavenDB: `Task640RqlNameLiveTests` hangs on a query when the class runs alone

## Context

Found on 2026-12-31 while running TASK-299's regression. `Birko.Data.Migrations.RavenDB.Tests` passes 43 of 43 as a whole
project, locally and in CI's live job. When `Task640RqlNameLiveTests` runs on its own
(`--filter FullyQualifiedName~Task640RqlNameLiveTests`), it fails **4 of 15**, the same 4 on every run, each after 45–67 s:

- `A_dotted_update_key_and_RenameField_still_work`
- `A_collection_named_with_a_quote_and_a_backslash_is_addressed_exactly`
- `A_collection_name_cannot_narrow_an_update`
- `RenameField_names_cannot_write_another_field_or_narrow_the_collection`

The message:

```
RavenException : An exception occurred while contacting
http://localhost:8080/databases/birko-task640-<guid>/queries?queryHash=14981754520138375738
System.TimeoutException: ... failed with timeout after 00:00:25
```

**Pre-existing:** a clean worktree at `ea882572`, without TASK-299, fails the same 4. The local container was the
RavenDB used all day, with other database containers stopped.

A query on a fresh per-test database blocks for the client's whole 25 s timeout. That looks like a wait for non-stale
results that never completes, which is the same area as [[TASK-1167]]: RavenDB auto indexes on a brand-new database. The
class passes inside the full project, possibly because earlier tests warm the server.

## Acceptance criteria

- [ ] The class run alone reproduces it; the hanging query is named (which RQL, which index, and whether it waits for
      non-stale results), and the cause is recorded
- [ ] Fixed (in the store or the test), the class passes alone and in the project, 5 runs each
- [ ] If the cause is the auto-index wait, TASK-1167 is told, since it is the same mechanism

## Human test plan

N/A — headless framework behaviour, covered by automated tests.
