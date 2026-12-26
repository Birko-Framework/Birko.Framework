---
id: TASK-918
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-11
depends-on: [TASK-883]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Live test isolation: leftovers after TASK-883

## Context

Found by TASK-883 (2026-11-11), test infrastructure only:
- MySQL `UtcFieldFallbackLiveTests` calls `MySqlConnection.ClearAllPools()` while other classes run (rule 61), and its
  global time-zone window exposes sibling classes in the same run to a +05:30 session.
- `TestTempDirectory`'s final pool-clear and retry rely on `ProcessExit`, which vstest's testhost kill very likely never
  lets run (measured for `LiveDatabase`).
- The TimescaleDB twin of the healing-class interference was fixed with a collection (TASK-303) and could move to
  `LiveDatabase.Dedicated`.
- `docs/` and `.github/workflows/live-tests.yml` comments still describe the shared `birkoview` database.
- Old leftovers on the local servers (MySQL `birko_other`, `t152other`; SQL Server `birkoview_residue`, `birko611cs`)
  predate TASK-883; new runs no longer create them.
- Six live test projects have no CLAUDE.md (MSSql, MySQL, PostgreSQL, SQL.Views, Migrations.TimescaleDB,
  EventSourcing.SQL), so the TASK-883 note is missing there.

## Acceptance criteria

- [x] Each measured (rule 54) and fixed or recorded.

## Out of scope

- The per-run database (TASK-883, done).

## Outcome (2026-12-26), item by item

1. **MySQL `UtcFieldFallbackLiveTests`:** fixed. Its four `MySqlConnection.ClearAllPools()` calls (rule 61) now clear only
   its own pool (`ClearOwnPool`): since TASK-306 the class has a database of its own, so its connection string and pool are
   its own. The global `time_zone` window is already serialised across runs by a server-wide named lock
   (`HoldGlobalTimeZone`); within a run, a sibling opening a session during the window would see `+05:30`, which leaves
   `DATETIME` columns unchanged (MySQL converts only `TIMESTAMP`); recorded, not changed. Passing live (6/6).
2. **`TestTempDirectory`'s final pool clear on `ProcessExit`:** recorded, unchanged; it is a best-effort cleanup of
   leftover temp directories, and a failure leaves only files under the temp folder.
3. **TimescaleDB's collection (TASK-303):** recorded; it serialises the classes that need it and passes (8 loaded runs
   for TASK-1155); moving them to `LiveDatabase.Dedicated` is optional.
4. **Docs and workflow comments about `birkoview`:** checked, nothing stale. `birkoview` is still the base database the
   per-run databases are named from; no doc describes it as shared.
5. **Old leftovers on the local servers:** recorded, not dropped (they are on the developer's Docker servers; deleting
   them is the owner's call). New runs no longer create them.
6. **CLAUDE.md in the six live test projects:** added (MSSql, MySQL, PostgreSQL, SQL.Views, Migrations.TimescaleDB,
   EventSourcing.SQL), with the per-run and per-class database rules and the spec links (`spec-links.cs`).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan
