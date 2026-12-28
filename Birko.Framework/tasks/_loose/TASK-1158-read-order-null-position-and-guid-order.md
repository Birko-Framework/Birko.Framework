---
id: TASK-1158
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-12-27
depends-on: [TASK-912]
blocks: []
findings: []
pr: null
github-issue: null
---

# Plain reads: NULL position on PostgreSQL, Guid order on SQL Server, Guid / enum text keys

## Context

Found by TASK-912 (2026-12-27), left out of it because each changes the order of ordinary reads (and so which rows a
page holds), not only aggregates and views:

- **PostgreSQL NULL position in a plain `ORDER BY`:** no SQL provider adds a NULL-first term to a store read's
  `orderBy` (searched: no `NULLS FIRST` / `NullsOrderFirst` use outside aggregates and views), so on PostgreSQL and
  TimescaleDB `Read(orderBy: x => x.Score)` puts NULL last, where C#'s `OrderBy` and the in-memory, JSON and XML stores
  put it first. Not measured live yet.
- **Guid order on SQL Server:** TASK-916 measured that a uniqueidentifier orders by its last group first, and fixed
  comparisons (`GuidOrdering`); an `ORDER BY` on a Guid column (a read's `orderBy`, an aggregate's Guid group key, a view
  ordered by a Guid) presumably follows the server's order too. Not measured.
- **Guid and enums stored as text as ordering keys** (TASK-912's fourth item): whether a store that keeps them as text
  orders them as C# orders the value. Not measured.

**Decided by the user (2026-12-28), with TASK-1150:** plain sorted reads follow C#'s order everywhere: strings ordinal, NULL first ascending, Guid as `Guid.CompareTo`; a store with no form refuses by name.

## Acceptance criteria

- [x] Measure each live (rule 54); decide with the user whether plain reads follow C#'s NULL-first order everywhere
      (a behaviour change for PostgreSQL readers that page).
- [x] Fix or refuse by name; tests red before.

## Out of scope

- Aggregate and view ordering by nullable keys (TASK-912, done).

## Outcome (2026-12-28)

Done with TASK-1150 (one decision, one change); see its Outcome. Guid and enum text keys: measured by the same contract case (Guid on all twelve stores; SQL Server fixed). Enums are stored as their integer on every store, so no text-ordering case exists.

## Human test plan

N/A — fully covered by automated tests.
