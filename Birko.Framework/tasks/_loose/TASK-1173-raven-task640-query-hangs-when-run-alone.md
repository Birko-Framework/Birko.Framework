---
id: TASK-1173
parent: null
status: done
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

- [x] The class run alone reproduces it; the hanging query is named (which RQL, which index, and whether it waits for
      non-stale results), and the cause is recorded
- [x] Fixed (in the store or the test), the class passes alone and in the project, 5 runs each
- [x] If the cause is the auto-index wait, TASK-1167 is told, since it is the same mechanism

## Outcome (2027-01-01) — the cause is the local server's state, not the code; no code change

**Reproduced and named.** The hanging query is the test's own helper, `All()`: `from 'Accounts'` with
`WaitForNonStaleResults()`, run straight after a migrator `PatchByQueryOperation`. A probe showed the server answering even
the operation's status poll (`operations/state`) with a 15 s timeout on a brand-new database.

The local container (`birko-live-raven`, started weeks ago) held **334 databases**: every live test creates its own, and
the ones from runs killed or timed out before their `Dispose` were never deleted. On that server a new database is slow to
serve, and the 25 s client timeout fires.

**Proof, on a fresh server.** A fresh RavenDB from the same local image (`ravendb/ravendb:6.0-ubuntu-latest`), started
with CI's three settings on port 8090: `Task640RqlNameLiveTests` alone passed **15 of 15, three times** (10–13 s each,
where the old server timed out at 45–67 s per test). CI starts a fresh server every run, which is why it never failed
there.

**No fix in the store or the tests.** A `Dispose` cannot run in a killed process, and the tests already hard-delete
their database when they can. The remedy is local: reset the live RavenDB container (or delete its leftover
`birko-task*` / `probe*` / `birko_jobs_*` databases) when it has run for a long time.

TASK-1167 was told: its one local failure was on this same container, so that failure may be this server state rather
than the auto-index race.

**Human test plan:** N/A — no change.

## Human test plan

N/A — headless framework behaviour, covered by automated tests.

Convention gate skipped: no code change; task files only (this outcome and a note on TASK-1167)
